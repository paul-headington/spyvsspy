using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spy.Core;
using Spy.Items;
using Spy.Map;
using Spy.Missions;
using Spy.NPC;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace Spy.EditorTools
{
    /// <summary>
    /// Generates the city, building interiors, building art, block backdrops, alley decorations, areas, doors and
    /// spawn points, hiding spots, drop points and the match referee in the Game scene. Menu: Spy → Greybox → Rebuild
    /// City. Re-running replaces World/BuildingArt/Decorations/Areas/Doors/SpawnPoints/HidingSpots/DropPoints/Match.
    ///
    /// All buildings share one world scale (Art/Buildings/buildings.json), and each block is packed from the
    /// buildings' footprints with alleys between them. Every run of buildings is solid for the block's full depth,
    /// and rear buildings fill the space behind, so nothing walkable hides behind art.
    /// </summary>
    public static class GreyboxCityGenerator
    {
        // ---------- Layout (tiles) ----------
        const int BlocksX = 4, BlocksY = 3;
        const int BlockW = 32, BlockH = 20;   // includes the pavement ring
        const int Road = 6;                   // road width between blocks
        const int Pavement = 2;               // pavement ring inside each block
        const int InnerW = BlockW - Pavement * 2, InnerH = BlockH - Pavement * 2; // 28 × 16 built-up area
        const float AlleyW = 2.4f;            // alley width: three player widths (players are 0.8 wide)
        const int InteriorGap = 30;           // distance from the city's east edge to the interiors

        const int CityW = BlocksX * BlockW + (BlocksX + 1) * Road;
        const int CityH = BlocksY * BlockH + (BlocksY + 1) * Road;
        const int OX = -CityW / 2, OY = -CityH / 2;
        const int InteriorX = OX + CityW + InteriorGap;

        const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        const string TileDir = "Assets/_Project/Art/Greybox/Tiles/";
        const string ArtDir = "Assets/_Project/Art/";
        const string RendererPath = "Assets/_Project/Settings/Rendering/Renderer2D.asset";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        // ---------- Building art (Art/Buildings/buildings.json) ----------
        //
        // Every building image is painted over a block-out template (tools/make-building-templates.ps1) and snapped
        // onto it (tools/normalise-building-art.ps1), so all of them share one scale: templatePixelsPerTile, with the
        // building's base line TemplateMargin px above the bottom of the canvas and centred horizontally.

        const string ManifestPath = "Assets/_Project/Art/Buildings/buildings.json";
        const int TemplateMargin = 16;   // must match tools/building-template.ps1

        [System.Serializable]
        class BuildingManifest
        {
            public float templatePixelsPerTile;
            public BuildingEntry[] buildings;
        }

        [System.Serializable]
        class BuildingEntry
        {
            public string art, kind;
            public float widthTiles;
            public float door = -1f;   // door centre, tiles from the left edge; -1 = centred
            public int storeys;
        }

        static BuildingManifest _manifest;
        static string[] ShopArt;                          // street-front shop names
        static (string name, int storeys)[] RearArt;      // rear buildings packed behind the street front

        static void LoadManifest()
        {
            _manifest = JsonUtility.FromJson<BuildingManifest>(File.ReadAllText(ManifestPath));
            var shops = new List<string>();
            var rear = new List<(string, int)>();
            foreach (var b in _manifest.buildings)
            {
                var name = Path.GetFileName(b.art);
                if (b.kind == "shop") shops.Add(name);
                else if (b.kind == "rear") rear.Add((name, b.storeys));
            }
            ShopArt = shops.ToArray();
            RearArt = rear.ToArray();
        }

        static BuildingEntry Entry(string relativePath)
        {
            foreach (var b in _manifest.buildings)
                if ($"Buildings/{b.art}.png" == relativePath) return b;
            throw new System.Exception($"{relativePath} is not in {ManifestPath}");
        }

        /// <summary>Sorting order for things hung above street level (washing lines): over players and buildings.</summary>
        const int OverheadOrder = 5;

        static readonly Dictionary<string, Tile> Tiles = new();
        static readonly Dictionary<string, ImportedSprite> SpriteCache = new();
        static Tilemap _ground, _walls;
        static Transform _art, _decor, _areas, _doors, _spawns, _spots, _drops, _sites;
        static int _shopIndex, _alleyIndex, _blockIndex, _rearIndex, _spotId;
        static int _blockX, _blockY;                 // block being built, for alley hints and routes
        static WaypointGraph _routes;
        static readonly List<float> _windows = new();   // shopfront centres along the block being built
        static readonly Dictionary<(int, int), (int sw, int se, int ne, int nw)> _blockCorners = new();
        static int _furnishArea;                     // interior being furnished
        static string _furnishName;

        struct ImportedSprite
        {
            public Sprite Sprite;
            public Rect Visible;        // opaque rect relative to the pivot, world units
            public float BaseWidth;     // building base width, world units
            public float Ppu;
            public float BottomPadding; // transparent rows below the opaque part, world units
            public float TextureHeight; // full texture height, world units
        }

        [MenuItem("Spy/Greybox/Rebuild City")]
        public static void RebuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild city",
                    "Regenerate the Game scene's World tilemaps, BuildingArt, Decorations, Areas, Doors and SpawnPoints?\nHand edits to them will be lost.",
                    "Rebuild", "Cancel")) return;
            Rebuild();
        }

        /// <summary>Batch mode entry point (also saves the docs snapshots).</summary>
        public static void RebuildBatch()
        {
            try
            {
                Rebuild();
                SaveSnapshot();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[CityGen] Failed: {e}");
                EditorApplication.Exit(1);
            }
        }

        public static void Rebuild()
        {
            SpriteCache.Clear();
            LoadManifest();
            MissionContentBuilder.EnsureContent();
            CharacterContentBuilder.EnsureContent();
            var npcPrefab = NpcContentBuilder.EnsurePrefab();
            GadgetContentBuilder.EnsureContent();
            LoadOrCreateTiles();
            CreateTrims();
            ConfigureYSorting();

            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var name in new[] { "World", "BuildingArt", "Decorations", "Areas", "Doors", "SpawnPoints", "HidingSpots", "DropPoints", "MissionSites", "Match", "NpcRoutes", "Npcs", "Map" })
            {
                var old = GameObject.Find(name);
                if (old != null) Object.DestroyImmediate(old);
            }

            var grid = new GameObject("World").AddComponent<Grid>();
            _ground = CreateTilemap(grid, "Ground", -10, collide: false, visible: true);
            _walls = CreateTilemap(grid, "Walls", -1, collide: true, visible: true);

            _art = new GameObject("BuildingArt").transform;
            _decor = new GameObject("Decorations").transform;
            _areas = new GameObject("Areas").transform;
            _doors = new GameObject("Doors").transform;
            _spawns = new GameObject("SpawnPoints").transform;
            _spots = new GameObject("HidingSpots").transform;
            _drops = new GameObject("DropPoints").transform;
            _sites = new GameObject("MissionSites").transform;
            _routes = new GameObject("NpcRoutes").AddComponent<WaypointGraph>();
            _blockCorners.Clear();
            _spotId = 100;
            _shopIndex = 0;
            _alleyIndex = 0;
            _blockIndex = 0;
            _rearIndex = 0;

            PaintCity();
            AddDropPoints();
            AddCitySites();
            ConnectBlockRoutes();
            var spawner = new GameObject("Npcs").AddComponent<NpcSpawner>();
            var spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("npcPrefab").objectReferenceValue = npcPrefab.GetComponent<Unity.Netcode.NetworkObject>();
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();
            var match = new GameObject("Match").AddComponent<MatchManager>();
            var so = new SerializedObject(match);
            // Load it again: saving the catalog re-imports it, which replaces the instance EnsureContent returned.
            so.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MissionCatalog>(MissionContentBuilder.CatalogPath);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            int buildings = 0;
            foreach (Transform t in _art) if (t.GetComponent<BuildingArt>() != null) buildings++;
            Debug.Log($"[CityGen] City {CityW}×{CityH} tiles, {buildings} buildings, {_alleyIndex} alleys, " +
                      $"{_decor.childCount} decorations, {_spots.childCount} hiding spots, {_drops.childCount} drop points, {_sites.childCount} mission sites, {_routes.Count} route points ({_routes.Edges.Count} edges), interiors at x={InteriorX}");
        }

        // ---------------- Sorting ----------------

        /// <summary>Y-sort: lower on screen draws in front. Buildings, props and players share sorting order 0.</summary>
        static void ConfigureYSorting()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererPath);
            var so = new SerializedObject(renderer);
            var mode = so.FindProperty("m_TransparencySortMode");
            var axis = so.FindProperty("m_TransparencySortAxis");
            if (mode == null || axis == null)
                throw new System.Exception("Renderer2DData transparency sort properties not found");
            mode.intValue = (int)TransparencySortMode.CustomAxis;
            axis.vector3Value = new Vector3(0, 1, 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true)) sr.sortingOrder = 0;
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // ---------------- Tiles ----------------

        static void LoadOrCreateTiles()
        {
            Directory.CreateDirectory(TileDir);
            Tile("Sidewalk", 0x9EA1A8, false);
            Tile("Road", 0x3F4249, false);
            Tile("Alley", 0x6B6A66, false);
            Tile("Yard", 0x7A6E62, false);
            Tile("Plaza", 0xB8AD93, false);
            Tile("Grass", 0x548C4C, false);
            Tile("Door", 0x8C5A26, false);
            Tile("FloorWood", 0x9A7350, false);
            Tile("FloorCarpet", 0x7A4A55, false);
            Tile("FloorTile", 0xCACAC4, false);
            Tile("Tree", 0x265C2B, true);
            Tile("Building", 0x6E6A80, true);
            Tile("BuildingEnterable", 0x8C5A4D, true);
            Tile("Fence", 0x2E3038, true);
            Tile("Fountain", 0x4D8CD9, true);
            Tile("WallInterior", 0x4A4552, true);
            Tile("Furniture", 0x5E4A3A, true);
            AssetDatabase.SaveAssets();
        }

        static void Tile(string name, int rgb, bool solid)
        {
            var assetPath = TileDir + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Tile>(assetPath);
            if (existing != null) { Tiles[name] = existing; return; }

            var color = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
            var pngPath = TileDir + name + ".png";
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 1f + (((x * 73856093) ^ (y * 19349663) ^ name.Length * 83492791) & 7) / 7f * 0.06f - 0.03f;
                bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                var c = color * n * (solid && edge ? 0.75f : 1f);
                c.a = 1f;
                tex.SetPixel(x, y, c);
            }
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(pngPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();

            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
            tile.colliderType = solid ? UnityEngine.Tilemaps.Tile.ColliderType.Grid : UnityEngine.Tilemaps.Tile.ColliderType.None;
            AssetDatabase.CreateAsset(tile, assetPath);
            Tiles[name] = tile;
        }

        // ---------------- Sprite import ----------------

        enum Scale { Template, FitWidth }

        /// <summary>
        /// Imports a transparent PNG as a sprite. Buildings (<see cref="Scale.Template"/>) use the manifest's
        /// templatePixelsPerTile with the pivot on the template's base line, centred, and a base width of exactly
        /// widthTiles. Props fit a width, with the pivot at the bottom-centre of their opaque pixels.
        /// </summary>
        static ImportedSprite ImportSprite(string relativePath, Scale scale, float target = 0f, bool tiled = false)
        {
            var key = $"{relativePath}@{scale}:{target}";
            if (SpriteCache.TryGetValue(key, out var cached)) return cached;

            var path = ArtDir + relativePath;
            var probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            probe.LoadImage(File.ReadAllBytes(path));
            var px = probe.GetPixels32();
            int w = probe.width, h = probe.height;

            // Generated transparent PNGs can carry faint, invisible haze far from the subject. It inflates
            // the sprite's outline (bounds, overdraw), so clear anything under ~12% opacity.
            int cleared = 0;
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a == 0 || px[i].a >= 32) continue;
                px[i] = new Color32(0, 0, 0, 0);
                cleared++;
            }
            if (cleared > 0)
            {
                probe.SetPixels32(px);
                probe.Apply();
                File.WriteAllBytes(path, probe.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                Debug.Log($"[CityGen] {relativePath}: cleared {cleared} near-transparent pixels");
            }
            Object.DestroyImmediate(probe);

            // Opaque extent of each row (y = 0 is the bottom row).
            var rowMin = new int[h];
            var rowMax = new int[h];
            int minY = -1, maxY = -1, visMinX = w, visMaxX = -1;
            for (int y = 0; y < h; y++)
            {
                rowMin[y] = -1; rowMax[y] = -1;
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a < 128) continue;
                    if (rowMin[y] < 0) rowMin[y] = x;
                    rowMax[y] = x;
                }
                if (rowMin[y] < 0) continue;
                if (minY < 0) minY = y;
                maxY = y;
                visMinX = Mathf.Min(visMinX, rowMin[y]);
                visMaxX = Mathf.Max(visMaxX, rowMax[y]);
            }
            if (minY < 0) throw new System.Exception($"{path} is fully transparent");

            bool template = scale == Scale.Template;
            float measuredW = visMaxX + 1 - visMinX;
            float ppu = template ? _manifest.templatePixelsPerTile : measuredW / target;
            float baseWidth = template ? Entry(relativePath).widthTiles : target;
            float pivotX = tiled || template ? w / 2f : visMinX + measuredW / 2f;
            int pivotY = template ? TemplateMargin : minY;

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = tiled ? new Vector2(0.5f, 0f) : new Vector2(pivotX / w, (float)pivotY / h);
            settings.spriteMeshType = tiled ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var result = new ImportedSprite
            {
                Sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path),
                Visible = new Rect((visMinX - pivotX) / ppu, 0f, (visMaxX - visMinX + 1) / ppu, (maxY + 1 - pivotY) / ppu),
                BaseWidth = baseWidth,
                Ppu = ppu,
                BottomPadding = pivotY / ppu,
                TextureHeight = h / ppu,
            };
            SpriteCache[key] = result;
            return result;
        }

        static Rect Mirror(Rect r) => new(-r.xMax, r.y, r.width, r.height);

        // ---------------- Blocks ----------------

        enum LotKind { Shop, Enterable, Alley }

        class Lot
        {
            public LotKind Kind;
            public float Width;
            public string Art;     // relative art path for buildings
            public bool Flip;
        }

        class EnterableSpec
        {
            public string Name, Art, Floor;     // Art: path under Art/, as in buildings.json
            public int AreaId, StreetDoorId, InsideDoorId, InteriorW, InteriorH;
            public Furnish Furnish;
            public WorldFlags LockedUntil;      // street door locked until this happens (None = open)
            public string StreetSite;           // mission site just outside the street door, if any
        }

        static float BaseWidth(string art) => ImportSprite(art, Scale.Template).BaseWidth;

        /// <summary>Where a building's door is relative to its centre, in tiles (from buildings.json).</summary>
        static float DoorOffset(string art)
        {
            var e = Entry(art);
            return e.door < 0 ? 0f : e.door - e.widthTiles / 2f;
        }
        static string ShopAt(int i) => $"Buildings/Shops/{ShopArt[(i + i / ShopArt.Length) % ShopArt.Length]}.png";

        /// <summary>
        /// Packs a block's 28-tile frontage: the enterable building (if any) and shops shoulder to shoulder, plus one or
        /// two alleys exactly <see cref="AlleyW"/> wide. Shops are chosen so their widths fill the frontage as closely as
        /// possible; the street front is then scaled by a few percent at most to close the last gap.
        /// </summary>
        static List<Lot> PlanBlock(EnterableSpec enterable, out float frontScale)
        {
            int alleys = enterable == null && _blockIndex % 3 == 0 ? 2 : 1;
            float target = InnerW - alleys * AlleyW;

            var buildings = new List<Lot>();
            float used = 0;
            if (enterable != null)
            {
                var art = enterable.Art;
                buildings.Add(new Lot { Kind = LotKind.Enterable, Width = BaseWidth(art), Art = art });
                used += buildings[0].Width;
            }

            // Shops while they fit, then whichever of "one more shop" or "swap the last shop" lands closest to the target.
            while (used + BaseWidth(ShopAt(_shopIndex)) <= target)
            {
                int i = _shopIndex++;
                var lot = new Lot { Kind = LotKind.Shop, Width = BaseWidth(ShopAt(i)), Art = ShopAt(i), Flip = i % 3 == 1 };
                // Enterable buildings sit mid-block; shops go either side of it.
                if (enterable != null && buildings.Count % 2 == 1) buildings.Insert(0, lot); else buildings.Add(lot);
                used += lot.Width;
            }
            float bestGap = Mathf.Abs(target - used);
            string bestArt = null;
            bool bestIsExtra = false;
            var lastShop = buildings.FindLast(b => b.Kind == LotKind.Shop);
            int lastIndex = lastShop == null ? -1 : buildings.IndexOf(lastShop);
            bool SameAs(int index, string art) => index >= 0 && index < buildings.Count && buildings[index].Art == art;
            foreach (var name in ShopArt)
            {
                var art = $"Buildings/Shops/{name}.png";
                // Never put two identical shops side by side.
                float extra = Mathf.Abs(target - (used + BaseWidth(art)));
                if (extra < bestGap && !SameAs(buildings.Count - 1, art)) { bestGap = extra; bestArt = art; bestIsExtra = true; }
                if (lastShop == null) continue;
                float swap = Mathf.Abs(target - (used - lastShop.Width + BaseWidth(art)));
                if (swap < bestGap && !SameAs(lastIndex - 1, art) && !SameAs(lastIndex + 1, art)) { bestGap = swap; bestArt = art; bestIsExtra = false; }
            }
            if (bestArt != null)
            {
                if (bestIsExtra) buildings.Add(new Lot { Kind = LotKind.Shop, Width = BaseWidth(bestArt), Art = bestArt, Flip = _shopIndex++ % 3 == 1 });
                else { var last = buildings.FindLast(b => b.Kind == LotKind.Shop); last.Art = bestArt; last.Width = BaseWidth(bestArt); }
            }

            used = 0;
            foreach (var b in buildings) used += b.Width;
            frontScale = target / used;
            foreach (var b in buildings) b.Width *= frontScale;

            var lots = new List<Lot>(buildings);
            for (int a = 0; a < alleys; a++)
            {
                // Alleys go between buildings, at a position that varies from block to block.
                int slots = lots.Count - 1;
                int at = alleys == 1 ? 1 + (_blockIndex % Mathf.Max(1, slots)) : 1 + a * (slots / 2 + 1);
                lots.Insert(Mathf.Clamp(at, 1, lots.Count - 1), new Lot { Kind = LotKind.Alley, Width = AlleyW });
            }
            return lots;
        }

        static void BuildBlock(int x0, int y0, EnterableSpec enterable, ref int interiorY)
        {
            var lots = PlanBlock(enterable, out float frontScale);
            _blockIndex++;
            float x = x0 + Pavement;
            int baseY = y0 + Pavement, northY = baseY + InnerH;
            float runStart = x;
            float runShortestFront = float.MaxValue;   // the lowest street-front roofline in the current run

            FillG(x0 + Pavement, baseY, InnerW, InnerH, "Yard");

            void EndRun(float end)
            {
                SolidRun(runStart, end, baseY);
                BackOfRun(runStart, end, baseY, runShortestFront);
            }

            foreach (var lot in lots)
            {
                if (lot.Kind == LotKind.Alley)
                {
                    EndRun(x);
                    AlleyFloor(x, lot.Width, baseY);
                    DressAlley(x, lot.Width, baseY, northY);
                    x += lot.Width;
                    runStart = x;
                    runShortestFront = float.MaxValue;
                    continue;
                }

                float centre = x + lot.Width / 2f;
                var name = lot.Kind == LotKind.Enterable ? $"Enterable: {enterable.Name}" : $"Shop: {Path.GetFileNameWithoutExtension(lot.Art)} ({x:0.#},{baseY})";
                float height = PlaceBuilding(name, lot.Art, centre, baseY, lot.Flip, frontScale);
                _windows.Add(centre);
                runShortestFront = Mathf.Min(runShortestFront, height);

                if (lot.Kind == LotKind.Enterable)
                    BuildInterior(enterable, centre + DoorOffset(lot.Art) * frontScale, baseY, ref interiorY);
                x += lot.Width;
            }
            EndRun(x);

            if (Mathf.Abs(x - (x0 + Pavement + InnerW)) > 0.01f)
                throw new System.Exception($"Block at ({x0},{y0}) fills {x - x0 - Pavement:0.##} tiles, expected {InnerW}");
        }

        /// <summary>A run of buildings is solid for the block's full depth, so nobody can stand behind a building.</summary>
        static void SolidRun(float fromX, float toX, int baseY)
        {
            var go = new GameObject($"Block collision ({fromX:0.#},{baseY})");
            go.transform.SetParent(_art, false);
            go.transform.position = new Vector3((fromX + toX) / 2f, baseY + InnerH / 2f, 0);
            go.AddComponent<BoxCollider2D>().size = new Vector2(toX - fromX, InnerH);
        }

        /// <summary>Places a street-front building standing on the block's south edge. Returns its visible height.</summary>
        static float PlaceBuilding(string name, string art, float centreX, int baseY, bool flip, float scale)
        {
            var imported = ImportSprite(art, Scale.Template);
            var go = new GameObject(name);
            go.transform.SetParent(_art, false);
            go.transform.position = new Vector3(centreX, baseY, 0);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = imported.Sprite;
            sr.flipX = flip;
            sr.sortingOrder = 0;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            var v = imported.Visible;
            var visible = new Rect(v.x * scale, 0f, v.width * scale, v.height * scale);
            go.AddComponent<BuildingArt>().Configure(flip ? Mirror(visible) : visible);
            return visible.height;
        }

        // ---------------- Back of the block ----------------

        /// <summary>How far a back-row building's roof may overhang the road north of its block (the road is 6 wide).</summary>
        const float MaxNorthOverhang = 5f;

        /// <summary>Rows of footprints per block: street front, middle, back. Each row's footprint is a third of the depth.</summary>
        const int Rows = 3;

        static ImportedSprite RearSprite(int i) =>
            ImportSprite($"Buildings/Rear/{RearArt[i].name}.png", Scale.Template);

        /// <summary>
        /// Everything behind a run of street-front buildings: a middle row and a back row of whole rear buildings.
        ///
        /// Every building has an imagined footprint a third of the block deep and its picture stands on the footprint's
        /// front edge, so each row shows its upper storey and roof above the row in front, and the back row's roofs
        /// overhang the road to the north (capped, and faded when a player walks under them). Each row starts no further
        /// back than just behind the lowest roofline in front of it, so no ground ever shows between rows.
        /// </summary>
        static void BackOfRun(float fromX, float toX, int baseY, float shortestFront)
        {
            if (toX <= fromX) return;
            RoofFill(fromX, toX, baseY);

            float rowDepth = InnerH / (float)Rows;
            float northY = baseY + InnerH;

            // Middle row: any design.
            float middleLine = baseY + Mathf.Min(rowDepth, shortestFront - 0.6f);
            var all = new List<int>();
            for (int i = 0; i < RearArt.Length; i++) all.Add(i);
            float shortestMiddle = PackRow("Middle", fromX, toX, baseY, middleLine, northY, all, stride: 3);

            // Back row: 3-storey designs only, so the overhang onto the north road stays even.
            float backLine = Mathf.Min(baseY + rowDepth * 2f, middleLine + shortestMiddle - 0.6f);
            var low = new List<int>();
            for (int i = 0; i < RearArt.Length; i++) if (RearArt[i].storeys == 3) low.Add(i);
            PackRow("Rear", fromX, toX, baseY, backLine, northY, low, stride: 2);
        }

        /// <summary>
        /// Packs whole buildings edge to edge across [fromX, toX] standing on <paramref name="line"/>, the first and last
        /// lined up exactly with the run's ends so alleys and block ends meet complete buildings. A building that would
        /// overhang the north road too far stands further forward instead. Returns the row's lowest roof height.
        /// </summary>
        static float PackRow(string label, float fromX, float toX, int baseY, float line, float northY, List<int> variants, int stride)
        {
            float width = toX - fromX;
            int Next() => variants[(_rearIndex++ * stride) % variants.Count];

            // Add footprints until they span the run, then make the last pick whichever variant (or none) lands
            // closest to the run's width. Buildings stand edge to edge, stretched horizontally (never vertically,
            // so storeys stay aligned) by the few percent needed to end exactly at both run edges.
            var picks = new List<int>();
            float Span(List<int> p) { float s = 0; foreach (var i in p) s += RearSprite(i).BaseWidth; return s; }
            while (picks.Count == 0 || Span(picks) < width) picks.Add(Next());
            if (picks.Count > 1)
            {
                int best = picks[^1];
                float bestGap = float.MaxValue;
                foreach (var v in variants)
                {
                    picks[^1] = v;
                    float gap = Mathf.Abs(Span(picks) - width);
                    if (gap < bestGap) { bestGap = gap; best = v; }
                }
                picks[^1] = best;
                picks.RemoveAt(picks.Count - 1);
                if (Mathf.Abs(Span(picks) - width) > bestGap) picks.Add(best);
            }

            float stretch = width / Span(picks);
            float cursor = fromX, shortest = float.MaxValue;

            for (int n = 0; n < picks.Count; n++)
            {
                var r = RearSprite(picks[n]);
                float w = r.BaseWidth * stretch, h = r.Visible.height;
                float standY = Mathf.Min(line, northY + MaxNorthOverhang - h);
                bool flip = (_rearIndex + n) % 2 == 1;

                var go = new GameObject($"{label}: {RearArt[picks[n]].name} ({cursor:0.#},{baseY})");
                go.transform.SetParent(_art, false);
                go.transform.position = new Vector3(cursor + w / 2f, standY, 0);
                go.transform.localScale = new Vector3(stretch, 1f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = r.Sprite;
                sr.flipX = flip;
                sr.sortingOrder = 0;                    // Y-sorted: rows further back draw behind rows in front
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                // Fades if a player ends up under it (the back row's overhang on the north road).
                var visible = new Rect(r.Visible.x * stretch, 0f, r.Visible.width * stretch, h);
                go.AddComponent<BuildingArt>().Configure(flip ? Mirror(visible) : visible);

                shortest = Mathf.Min(shortest, standY + h - line);
                cursor += w;
            }
            return shortest;
        }

        // ---------------- Block trims (procedural, seamless) ----------------
        //
        // Drawn in code rather than generated: they must tile seamlessly and line up exactly with lot edges.

        const string TrimDir = "Assets/_Project/Art/Greybox/Trims/";
        const int TrimPx = 128;                      // texture pixels per tile
        static readonly Color32 RoofBase = new(62, 61, 70, 255);
        static readonly Color32 RoofSeam = new(52, 51, 59, 255);

        delegate Color32 PixelFn(int x, int y, int w, int h);

        /// <summary>Writes a procedural texture and imports it as a repeating, bottom-centre-pivoted tiled sprite.</summary>
        static Sprite TrimSprite(string name, int w, int h, PixelFn pixel)
        {
            Directory.CreateDirectory(TrimDir);
            var path = TrimDir + name + ".png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = pixel(x, y, w, h);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = TrimPx;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, 0f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Sprite _roof, _wallShadow, _alleyFloor, _dropMarker;

        static void CreateTrims()
        {
            // Low flat roofs, only glimpsed between rear buildings: dark so gaps read as shadowed roofs.
            _roof = TrimSprite("roof", TrimPx * 2, TrimPx * 2, (x, y, w, h) =>
            {
                int row = y / (TrimPx / 2);
                bool seam = y % (TrimPx / 2) < 3;
                bool joint = (x + (row % 2) * TrimPx / 2) % TrimPx < 3;
                return seam || joint ? RoofSeam : RoofBase;
            });

            // Contact shadow on the alley floor at the foot of a wall: dark to clear across 0.6 tiles.
            int shadowW = TrimPx * 6 / 10;
            // Alley paving: worn slabs, half a tile each, rows staggered.
            var paving = new Color32(107, 106, 102, 255);
            var pavingJoint = new Color32(88, 87, 84, 255);
            // Drop point marker: a soft disc with a brighter rim, tinted per drop point.
            _dropMarker = TrimSprite("drop-marker", TrimPx, TrimPx, (x, y, w, h) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(w / 2f, h / 2f)) / (w / 2f);
                byte a = d > 1f ? (byte)0 : d > 0.82f ? (byte)255 : (byte)110;
                return new Color32(255, 255, 255, a);
            });
            _alleyFloor = TrimSprite("alley-floor", TrimPx, TrimPx, (x, y, w, h) =>
            {
                int half = TrimPx / 2;
                bool rowJoint = y % half < 3;
                bool colJoint = (x + (y / half % 2) * half / 2) % half < 3;
                return rowJoint || colJoint ? pavingJoint : paving;
            });

            _wallShadow = TrimSprite("wall-shadow", shadowW, 8, (x, y, w, h) =>
            {
                float t = 1f - (float)x / (w - 1);
                return new Color32(10, 10, 14, (byte)(150 * t * t));
            });
        }

        static void TiledTrim(string name, Sprite sprite, Vector2 position, Vector2 size, int order, bool flipX = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_art, false);
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            sr.flipX = flipX;
            sr.sortingOrder = order;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
        }

        /// <summary>Low roofs under a run of lots, glimpsed only between and above rear buildings.</summary>
        static void RoofFill(float fromX, float toX, int baseY)
        {
            // Below everything Y-sorted, above the ground.
            TiledTrim($"Roof ({fromX:0.#},{baseY})", _roof, new Vector2((fromX + toX) / 2f, baseY), new Vector2(toX - fromX, InnerH), order: -9);
        }

        /// <summary>
        /// An alley's paving (a sprite, since alleys aren't whole tiles wide) plus soft contact shadows at the foot of
        /// each wall. The paving runs past the block's north edge under the back row's overhang.
        /// </summary>
        static void AlleyFloor(float x, float width, int baseY)
        {
            TiledTrim($"AlleyFloor ({x:0.#},{baseY})", _alleyFloor, new Vector2(x + width / 2f, baseY), new Vector2(width, InnerH), order: -9);
            float shadowW = 0.5f;
            TiledTrim($"AlleyShadow L ({x:0.#},{baseY})", _wallShadow, new Vector2(x + shadowW / 2f, baseY), new Vector2(shadowW, InnerH), order: -8);
            TiledTrim($"AlleyShadow R ({x:0.#},{baseY})", _wallShadow, new Vector2(x + width - shadowW / 2f, baseY), new Vector2(shadowW, InnerH), order: -8, flipX: true);
        }

        // ---------------- Decorations ----------------

        /// <summary>A prop standing on the ground (Y-sorted), optionally solid at its foot.</summary>
        static void PlaceProp(string art, Vector2 basePosition, float widthTiles, bool solid, bool flip = false, int order = 0)
        {
            var imported = ImportSprite($"Props/{art}.png", Scale.FitWidth, widthTiles);
            var go = new GameObject($"{art} ({basePosition.x:0.#},{basePosition.y:0.#})");
            go.transform.SetParent(_decor, false);
            go.transform.position = basePosition;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = imported.Sprite;
            sr.flipX = flip;
            sr.sortingOrder = order;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;

            if (solid)
            {
                // Block only the prop's footprint (its lower part), so players can stand just behind its top.
                var box = go.AddComponent<BoxCollider2D>();
                float depth = Mathf.Min(imported.Visible.height * 0.5f, 1.2f);
                box.size = new Vector2(imported.Visible.width * 0.9f, depth);
                box.offset = new Vector2(0, depth / 2f);
            }
        }

        /// <summary>
        /// Dresses an alley: dumpster and rubbish against alternate walls, washing lines overhead. Alleys are only
        /// three players wide, so props are narrow and leave a lane a little wider than a player.
        /// </summary>
        static void DressAlley(float x, float width, int baseY, int northY)
        {
            int k = _alleyIndex++;
            bool dumpsterLeft = k % 2 == 0;
            // Centre of a prop of the given width hugging the left or right wall.
            float Left(float w) => x + 0.05f + w / 2f;
            float Right(float w) => x + width - 0.05f - w / 2f;

            const float dumpsterW = 1.3f, trashW = 1.2f, boxesW = 1.0f, catW = 0.6f;
            var dumpster = new Vector2(dumpsterLeft ? Left(dumpsterW) : Right(dumpsterW), baseY + 3.5f);
            var trash = new Vector2(dumpsterLeft ? Right(trashW) : Left(trashW), baseY + 8.5f);
            PlaceProp("dumpster", dumpster, dumpsterW, solid: true, flip: !dumpsterLeft);
            PlaceProp("trash", trash, trashW, solid: true, flip: dumpsterLeft);
            // Both are hiding spots, searched from the lane beside them.
            string hint = AlleyHint();
            AddSpot("dumpster", dumpster + new Vector2(0, 0.5f), Area.City, hint);
            AddSpot("bin", trash + new Vector2(0, 0.5f), Area.City, hint);
            if (k % 3 != 2) PlaceProp("boxes", new Vector2(dumpsterLeft ? Left(boxesW) : Right(boxesW), baseY + 12.5f), boxesW, solid: true);
            if (k % 2 == 1) PlaceProp("cat", new Vector2(dumpsterLeft ? Right(catW) : Left(catW), baseY + 5.2f), catW, solid: false, flip: k % 4 == 1);

            // Washing lines span wall to wall, drawn above everything at street level.
            foreach (float y in k % 2 == 0 ? new[] { baseY + 6f } : new[] { baseY + 4.5f, baseY + 10.5f })
                PlaceProp("washing-line", new Vector2(x + width / 2f, y), width + 1f, solid: false, order: OverheadOrder);
        }

        // ---------------- Pedestrian routes ----------------

        /// <summary>
        /// The pavement ring round a block (2 tiles wide, buildings start inside it): corners, the middle of each side,
        /// and a window-shopping point in front of every shopfront on the south side. The plaza and park also get
        /// hangout points inside, joined to the ring by paths that avoid the fountain and trees.
        /// </summary>
        static void AddBlockRoutes(int x0, int y0, int bx, int by)
        {
            var g = _routes;
            float s = y0 + Pavement / 2f, n = y0 + BlockH - Pavement / 2f;
            float w = x0 + Pavement / 2f, e = x0 + BlockW - Pavement / 2f;
            float midX = x0 + BlockW / 2f, midY = y0 + BlockH / 2f;
            int sw = g.AddNode(new Vector2(w, s)), se = g.AddNode(new Vector2(e, s));
            int ne = g.AddNode(new Vector2(e, n)), nw = g.AddNode(new Vector2(w, n));
            int wm = g.AddNode(new Vector2(w, midY)), em = g.AddNode(new Vector2(e, midY)), nm = g.AddNode(new Vector2(midX, n));

            void Chain(params int[] ids) { for (int i = 1; i < ids.Length; i++) g.Connect(ids[i - 1], ids[i]); }

            // South side: shop windows (or just the middle for open blocks).
            var south = new List<int> { sw };
            var xs = _windows.Count > 0 ? _windows.OrderBy(x => x).ToList() : new List<float> { midX };
            foreach (var x in xs) south.Add(g.AddNode(new Vector2(x, s), _windows.Count > 0 ? WaypointGraph.Spot.Window : WaypointGraph.Spot.Path));
            south.Add(se);
            Chain(south.ToArray());
            Chain(se, em, ne, nm, nw, wm, sw);

            if ((bx, by) == (1, 1))
            {
                // Plaza: four hangouts round the fountain, in a diamond.
                float cx = x0 + BlockW / 2f, cy = y0 + BlockH / 2f;
                int hw = g.AddNode(new Vector2(cx - 4f, cy), WaypointGraph.Spot.Hangout);
                int he = g.AddNode(new Vector2(cx + 4f, cy), WaypointGraph.Spot.Hangout);
                int hn = g.AddNode(new Vector2(cx, cy + 4f), WaypointGraph.Spot.Hangout);
                int hs = g.AddNode(new Vector2(cx, cy - 4f), WaypointGraph.Spot.Hangout);
                Chain(hw, hn, he, hs, hw);
                g.Connect(hw, wm); g.Connect(he, em); g.Connect(hn, nm); g.Connect(hs, south[1]);
            }
            else if ((bx, by) == (2, 1))
            {
                // Park: a lawn path clear of the trees (at 6,5 15,11 24,5 9,15 27,14), plus a bench by the north edge.
                int a = g.AddNode(new Vector2(x0 + 12.5f, y0 + 8.5f), WaypointGraph.Spot.Hangout);
                int b = g.AddNode(new Vector2(x0 + 21.5f, y0 + 8.5f), WaypointGraph.Spot.Hangout);
                int c = g.AddNode(new Vector2(midX, y0 + 16.5f), WaypointGraph.Spot.Hangout);
                Chain(wm, a, b, em);
                g.Connect(c, nm);
            }
            _blockCorners[(bx, by)] = (sw, se, ne, nw);
        }

        /// <summary>Crossings: each block's pavement corners join the facing corners of its neighbours across the road.</summary>
        static void ConnectBlockRoutes()
        {
            foreach (var kv in _blockCorners)
            {
                var (bx, by) = kv.Key;
                var c = kv.Value;
                if (_blockCorners.TryGetValue((bx + 1, by), out var right))
                {
                    _routes.Connect(c.se, right.sw);
                    _routes.Connect(c.ne, right.nw);
                }
                if (_blockCorners.TryGetValue((bx, by + 1), out var up))
                {
                    _routes.Connect(c.nw, up.sw);
                    _routes.Connect(c.ne, up.se);
                }
            }
        }

        // ---------------- Hiding spots and drop points ----------------

        static string AlleyHint()
        {
            string row = _blockY switch { 0 => "south", 1 => "middle", _ => "north" };
            string col = _blockX switch { 0 => "far west", 1 => "west", 2 => "east", _ => "far east" };
            return $"an alley ({row}, {col})";
        }

        static void AddSpot(string label, Vector2 position, int areaId, string hint)
        {
            var go = new GameObject($"Spot {_spotId}: {label} ({hint})");
            go.transform.SetParent(_spots, false);
            go.transform.position = position;
            go.AddComponent<HidingSpot>().Configure(_spotId++, areaId, label, hint);
        }

        /// <summary>A spot on furniture in the interior being furnished (world position of its centre).</summary>
        static void FurnitureSpot(string label, float x, float y) =>
            AddSpot(label, new Vector2(x, y), _furnishArea, $"inside the {_furnishName}");

        static void InteriorSite(string key, float x, float y, string name, WorldFlags alt = WorldFlags.None) =>
            AddSite(key, new Vector2(x, y), _furnishArea, name, alt: alt);

        /// <summary>A mission site: a small marker on the ground where a step happens.</summary>
        static void AddSite(string key, Vector2 position, int areaId, string name,
            WorldFlags show = WorldFlags.None, WorldFlags alt = WorldFlags.None, float size = 1.1f, Color? color = null)
        {
            var go = new GameObject($"Site {key}: {name}");
            go.transform.SetParent(_sites, false);
            go.transform.position = position;
            var marker = new GameObject("Marker").AddComponent<SpriteRenderer>();
            marker.transform.SetParent(go.transform, false);
            marker.sprite = _dropMarker;
            marker.transform.localPosition = new Vector3(0, -size / 2f, 0);
            marker.transform.localScale = new Vector3(size, size, 1f);
            marker.color = color ?? new Color(0.95f, 0.35f, 0.3f, 0.6f);
            marker.sortingOrder = -5;
            go.AddComponent<MissionSite>().Configure(key, areaId, name, marker, show, alt);
        }

        /// <summary>City-wide sites: the substation, garage and gate on the outer roads, and the VIP's spot.</summary>
        static void AddCitySites()
        {
            const int pitchX = BlockW + Road, pitchY = BlockH + Road;
            float midY = OY + pitchY + Road + BlockH / 2f;
            AddSite(MissionContentBuilder.Substation, new Vector2(OX + Road / 2f, midY), Area.City, "the substation");
            AddSite(MissionContentBuilder.Garage, new Vector2(OX + CityW - Road / 2f, midY), Area.City, "the garage");
            AddSite(MissionContentBuilder.CityGate, new Vector2(OX + CityW - Road / 2f, OY + Road / 2f), Area.City, "the city gate");
            // The VIP stands near the fountain when visiting (shown only then).
            float cx = OX + pitchX + Road + BlockW / 2f, cy = OY + pitchY + Road + BlockH / 2f;
            AddSite(MissionContentBuilder.Vip, new Vector2(cx + 5f, cy + 2f), Area.City, "the VIP",
                show: WorldFlags.VipPresent, size: 1.4f, color: new Color(1f, 0.84f, 0.2f, 0.95f));
        }

        /// <summary>Public landmarks where spies deliver: two in the open blocks, two on the south road.</summary>
        static void AddDropPoints()
        {
            const int pitchX = BlockW + Road, pitchY = BlockH + Road;
            int plazaX = pitchX + Road + OX, parkX = 2 * pitchX + Road + OX, midY = pitchY + Road + OY;
            var points = new (string name, Vector2 pos, Color color)[]
            {
                ("the plaza fountain", new Vector2(plazaX + BlockW / 2f, midY + BlockH / 2f - 2.2f), new Color(1f, 0.45f, 0.85f)),
                ("the park lawn", new Vector2(parkX + 20f, midY + 9f), new Color(1f, 0.75f, 0.3f)),
                ("the south-west crossroads", new Vector2(OX + pitchX + Road / 2f, OY + Road / 2f), new Color(0.45f, 0.8f, 1f)),
                ("the south-east crossroads", new Vector2(OX + 3 * pitchX + Road / 2f, OY + Road / 2f), new Color(0.6f, 1f, 0.5f)),
            };
            for (int i = 0; i < points.Length; i++)
            {
                var go = new GameObject($"Drop {i + 1}: {points[i].name}");
                go.transform.SetParent(_drops, false);
                go.transform.position = points[i].pos;
                var marker = new GameObject("Marker").AddComponent<SpriteRenderer>();
                marker.transform.SetParent(go.transform, false);
                marker.sprite = _dropMarker;                         // bottom-centre pivot, so lower it by half
                marker.transform.localPosition = new Vector3(0, -0.9f, 0);
                marker.transform.localScale = new Vector3(1.8f, 1.8f, 1f);
                marker.color = new Color(points[i].color.r, points[i].color.g, points[i].color.b, 0.8f);
                marker.sortingOrder = -5;   // on the ground, under players
                go.AddComponent<DropPoint>().Configure(i + 1, Area.City, points[i].name, marker);
            }
        }

        // ---------------- Painting ----------------

        static Tilemap CreateTilemap(Grid grid, string name, int order, bool collide, bool visible)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid.transform, false);
            var map = go.AddComponent<Tilemap>();
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingOrder = order;
            tr.enabled = visible;
            // Plain per-tile colliders: merging into a CompositeCollider2D produced no geometry in Unity 6.6.
            if (collide) go.AddComponent<TilemapCollider2D>();
            return map;
        }

        static void G(int x, int y, string tile) => _ground.SetTile(new Vector3Int(x, y, 0), Tiles[tile]);
        static void W(int x, int y, string tile) => _walls.SetTile(new Vector3Int(x, y, 0), Tiles[tile]);
        static void ClearW(int x, int y) => _walls.SetTile(new Vector3Int(x, y, 0), null);

        static void FillG(int x0, int y0, int w, int h, string tile)
        {
            for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++)
                G(x, y, tile);
        }

        static void FillW(int x0, int y0, int w, int h, string tile)
        {
            for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++)
                W(x, y, tile);
        }

        static void PaintCity()
        {
            const int pitchX = BlockW + Road, pitchY = BlockH + Road;
            for (int i = 0; i < CityW; i++)
            for (int j = 0; j < CityH; j++)
            {
                bool road = i % pitchX < Road || j % pitchY < Road;
                G(i + OX, j + OY, road ? "Road" : "Sidewalk");
                if (i == 0 || j == 0 || i == CityW - 1 || j == CityH - 1) W(i + OX, j + OY, "Fence");
            }

            var cafe = new EnterableSpec { Name = "Café", Art = "Buildings/Enterable/cafe.png", AreaId = 1, StreetDoorId = 10, InsideDoorId = 11, InteriorW = 16, InteriorH = 11, Floor = "FloorWood", Furnish = CafeFurniture };
            var office = new EnterableSpec { Name = "Office", Art = "Buildings/Enterable/office.png", AreaId = 2, StreetDoorId = 20, InsideDoorId = 21, InteriorW = 24, InteriorH = 14, Floor = "FloorCarpet", Furnish = OfficeFurniture };
            var museum = new EnterableSpec { Name = "Museum", Art = "Buildings/Enterable/museum.png", AreaId = 3, StreetDoorId = 30, InsideDoorId = 31, InteriorW = 28, InteriorH = 18, Floor = "FloorTile", Furnish = MuseumFurniture };
            // A private house (the apartment art, door off to one side), locked until a Safe Cracker picks it.
            var townhouse = new EnterableSpec { Name = "Townhouse", Art = "Buildings/Shops/apartment.png", AreaId = 4, StreetDoorId = 40, InsideDoorId = 41, InteriorW = 14, InteriorH = 10, Floor = "FloorWood", Furnish = TownhouseFurniture,
                                                LockedUntil = WorldFlags.TownhouseOpen, StreetSite = MissionContentBuilder.TownhouseDoor };

            int interiorY = OY + 6;
            for (int by = BlocksY - 1; by >= 0; by--)
            for (int bx = 0; bx < BlocksX; bx++)
            {
                int x0 = bx * pitchX + Road + OX, y0 = by * pitchY + Road + OY;
                _blockX = bx; _blockY = by;
                _windows.Clear();
                switch ((bx, by))
                {
                    case (1, 1): Plaza(x0, y0); break;
                    case (2, 1): Park(x0, y0); break;
                    case (0, 1): BuildBlock(x0, y0, cafe, ref interiorY); break;
                    case (3, 1): BuildBlock(x0, y0, office, ref interiorY); break;
                    case (1, 2): BuildBlock(x0, y0, museum, ref interiorY); break;
                    case (2, 2): BuildBlock(x0, y0, townhouse, ref interiorY); break;
                    default: BuildBlock(x0, y0, null, ref interiorY); break;
                }
                AddBlockRoutes(x0, y0, bx, by);
            }

            AddArea(Area.City, "City", new Rect(OX, OY, CityW, CityH));
        }

        static void Plaza(int x0, int y0)
        {
            FillG(x0 + Pavement, y0 + Pavement, InnerW, InnerH, "Plaza");
            int cx = x0 + BlockW / 2, cy = y0 + BlockH / 2;
            FillW(cx - 1, cy - 1, 2, 2, "Fountain");

            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI * 2f / 10f;
                var p = new GameObject($"Spawn{k}");
                p.transform.SetParent(_spawns, false);
                p.transform.position = new Vector3(cx + Mathf.Cos(a) * 4f, cy + Mathf.Sin(a) * 4f, 0);
                p.AddComponent<PlayerSpawnPoint>();
            }
        }

        static void Park(int x0, int y0)
        {
            FillG(x0 + Pavement, y0 + Pavement, InnerW, InnerH, "Grass");
            // Sparse trees: final tree art will be big, so keep plenty of space between them.
            foreach (var (tx, ty) in new[] { (6, 5), (15, 11), (24, 5), (9, 15), (27, 14) })
                W(x0 + tx, y0 + ty, "Tree");
            AddSite(MissionContentBuilder.RadioMast, new Vector2(x0 + 8.5f, y0 + 11.5f), Area.City, "the radio mast");
        }

        delegate void Furnish(int x, int y, int w, int h);

        static void BuildInterior(EnterableSpec spec, float streetDoorX, int baseY, ref int interiorY)
        {
            int ix = InteriorX, iy = interiorY, iw = spec.InteriorW, ih = spec.InteriorH;
            interiorY += ih + 8;

            FillG(ix, iy, iw, ih, spec.Floor);
            for (int x = ix; x < ix + iw; x++) { W(x, iy, "WallInterior"); W(x, iy + ih - 1, "WallInterior"); }
            for (int y = iy; y < iy + ih; y++) { W(ix, y, "WallInterior"); W(ix + iw - 1, y, "WallInterior"); }
            int innerDoorX = ix + iw / 2;
            ClearW(innerDoorX, iy);
            G(innerDoorX, iy, "Door");
            _furnishArea = spec.AreaId;
            _furnishName = spec.Name;
            spec.Furnish(ix, iy, iw, ih);

            AddArea(spec.AreaId, spec.Name, new Rect(ix - 1, iy - 1, iw + 2, ih + 2));

            // The street door sits just inside the building's front edge, under its centred door art.
            var street = AddDoor($"{spec.Name} (street)", new Vector2(streetDoorX, baseY + 0.5f));
            var inside = AddDoor($"{spec.Name} (inside)", new Vector2(innerDoorX + 0.5f, iy + 0.5f));
            street.Configure(spec.StreetDoorId, Area.City, inside, new Vector2(0, -1.5f), spec.LockedUntil);
            if (spec.StreetSite != null)
                AddSite(spec.StreetSite, new Vector2(streetDoorX, baseY - 1.2f), Area.City, $"the {spec.Name.ToLower()} door");
            inside.Configure(spec.InsideDoorId, spec.AreaId, street, new Vector2(0, 1.5f));
        }

        // Furniture keeps the entrance column (x + w/2) and the row in front of the door clear.

        static void CafeFurniture(int x, int y, int w, int h)
        {
            FillW(x + 1, y + h - 3, w - 2, 2, "Furniture");          // counter along the back
            foreach (var (tx, ty) in new[] { (3, 3), (11, 3), (3, 6), (5, 8), (11, 6) })
                FillW(x + tx, y + ty, 2, 1, "Furniture");              // tables
            FurnitureSpot("counter", x + 3.5f, y + h - 2.5f);
            FurnitureSpot("counter", x + w - 3.5f, y + h - 2.5f);
            foreach (var (tx, ty) in new[] { (3, 3), (11, 6), (5, 8) })
                FurnitureSpot("table", x + tx + 1f, y + ty + 0.5f);
            InteriorSite(MissionContentBuilder.CafeBug, x + 13.5f, y + 3.5f, "the Café");
        }

        static void OfficeFurniture(int x, int y, int w, int h)
        {
            int split = x + 10;
            for (int yy = y + 1; yy < y + h - 1; yy++)
                if (yy < y + 5 || yy > y + 8) W(split, yy, "WallInterior"); // divider with a doorway
            foreach (var (tx, ty) in new[] { (2, 3), (2, 7), (2, 10), (6, 3), (6, 7), (6, 10), (15, 3), (19, 3), (15, 10), (19, 10) })
                FillW(x + tx, y + ty, 3, 1, "Furniture");              // desks
            foreach (var (tx, ty) in new[] { (2, 3), (6, 7), (2, 10), (15, 3), (19, 10), (15, 10) })
                FurnitureSpot("desk", x + tx + 1.5f, y + ty + 0.5f);
            InteriorSite(MissionContentBuilder.OfficeWindow, x + 20.5f, y + 12.5f, "the Office top-floor window");
            InteriorSite(MissionContentBuilder.OfficeCopier, x + 4.5f, y + 12.5f, "the Office copier");
            InteriorSite(MissionContentBuilder.OfficeFiles, x + 14.5f, y + 12.5f, "the Office files");
            InteriorSite(MissionContentBuilder.OfficeBug, x + 8.5f, y + 5.5f, "the Office");
        }

        static void MuseumFurniture(int x, int y, int w, int h)
        {
            foreach (int split in new[] { x + 9, x + 19 })
                for (int yy = y + 1; yy < y + h - 1; yy++)
                    if (yy < y + 7 || yy > y + 10) W(split, yy, "WallInterior");
            foreach (var (tx, ty) in new[] { (3, 4), (6, 12), (3, 14), (12, 5), (16, 13), (23, 5), (25, 12), (22, 14) })
                W(x + tx, y + ty, "Furniture");                        // display pedestals
            foreach (var (tx, ty) in new[] { (3, 4), (6, 12), (12, 5), (23, 5), (25, 12) })
                FurnitureSpot("display case", x + tx + 0.5f, y + ty + 0.5f);
            InteriorSite(MissionContentBuilder.MuseumVault, x + 26.5f, y + 8.5f, "the Museum vault", alt: WorldFlags.VaultBlown);
            InteriorSite(MissionContentBuilder.MuseumDiamond, x + 14.5f, y + 15.5f, "the diamond case");
            InteriorSite(MissionContentBuilder.MuseumBug, x + 4.5f, y + 9.5f, "the Museum");
        }

        /// <summary>No hiding spots here: it's locked until someone picks it, so items there could be unreachable.</summary>
        static void TownhouseFurniture(int x, int y, int w, int h)
        {
            FillW(x + 2, y + 5, 3, 1, "Furniture");                    // sofa
            FillW(x + 1, y + h - 2, 4, 1, "Furniture");                // bookcase
            FillW(x + 10, y + h - 2, 3, 1, "Furniture");               // sideboard
            InteriorSite(MissionContentBuilder.TownhouseSafe, x + 11.5f, y + 6.5f, "the townhouse safe");
        }

        static void AddArea(int id, string name, Rect bounds)
        {
            var go = new GameObject($"Area: {name}");
            go.transform.SetParent(_areas, false);
            go.AddComponent<Area>().Configure(id, name, bounds);
        }

        static Door AddDoor(string name, Vector2 position)
        {
            var go = new GameObject($"Door: {name}");
            go.transform.SetParent(_doors, false);
            go.transform.position = position;
            return go.AddComponent<Door>();
        }

        // ---------------- Snapshots ----------------

        [MenuItem("Spy/Greybox/Save Map Snapshot")]
        public static void SaveSnapshot()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Render(new Rect(OX - 2, OY - 2, InteriorX + 32 - (OX - 2), CityH + 4), 10, "docs/m2-city-map.png");
            // Close-ups of the Café block and the Office block, at roughly in-game zoom.
            int midY = OY + Road + BlockH + Road;
            Render(new Rect(OX + Road - 2, midY - 4, BlockW + 4, BlockH + 8), 32, "docs/m2-block-closeup.png");
            Render(new Rect(OX + 3 * (BlockW + Road) + Road - 2, midY - 4, BlockW + 4, BlockH + 8), 32, "docs/m2-block-closeup-2.png");
        }

        static void Render(Rect rect, int ppu, string file)
        {
            int w = (int)(rect.width * ppu), h = (int)(rect.height * ppu);
            var go = new GameObject("SnapshotCam");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = rect.height / 2;
            cam.aspect = rect.width / rect.height;
            cam.transform.position = new Vector3(rect.center.x, rect.center.y, -10);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);

            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(rt);
            Debug.Log($"[CityGen] Snapshot saved to {file} ({w}×{h})");
        }
    }
}
