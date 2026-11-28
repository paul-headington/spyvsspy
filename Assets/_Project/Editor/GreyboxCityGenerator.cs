using System.Collections.Generic;
using System.IO;
using Spy.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Spy.EditorTools
{
    /// <summary>
    /// Generates the greybox city, building interiors, areas, doors and spawn points in the Game scene.
    /// Menu: Spy → Greybox → Rebuild City. Re-running replaces World/Areas/Doors/SpawnPoints.
    ///
    /// Spacing is generous on purpose: final building art will be drawn taller than its footprint
    /// (extending north), so every building keeps clear space behind it where players can't get lost.
    /// </summary>
    public static class GreyboxCityGenerator
    {
        // ---------- Layout (tiles) ----------
        const int BlocksX = 4, BlocksY = 3;
        const int BlockW = 24, BlockH = 20;   // includes the pavement ring
        const int Road = 6;                   // road width between blocks
        const int Pavement = 2;               // pavement ring inside each block
        const int FrontMargin = 2;            // space between pavement and a building's front (door side)
        const int BuildingH = 8;              // leaves BlockH - Pavement - FrontMargin - BuildingH = 8 clear rows behind
        const int SmallW = 6, SmallGap = 6;   // two small buildings per ordinary block
        const int EnterableW = 12;            // one enterable building per block
        const int InteriorGap = 30;           // distance from the city's east edge to the interiors

        const int CityW = BlocksX * BlockW + (BlocksX + 1) * Road;
        const int CityH = BlocksY * BlockH + (BlocksY + 1) * Road;
        const int OX = -CityW / 2, OY = -CityH / 2;
        const int InteriorX = OX + CityW + InteriorGap;

        const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        const string TileDir = "Assets/_Project/Art/Greybox/Tiles/";

        static readonly Dictionary<string, Tile> Tiles = new();
        static Tilemap _ground, _walls;
        static Transform _areas, _doors, _spawns;

        [MenuItem("Spy/Greybox/Rebuild City")]
        public static void RebuildFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild greybox city",
                    "Regenerate the Game scene's World tilemaps, Areas, Doors and SpawnPoints?\nHand edits to them will be lost.",
                    "Rebuild", "Cancel")) return;
            Rebuild();
        }

        /// <summary>Batch mode entry point (also saves docs/m2-city-map.png).</summary>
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
            LoadOrCreateTiles();

            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var name in new[] { "World", "Areas", "Doors", "SpawnPoints", "Map" })
            {
                var old = GameObject.Find(name);
                if (old != null) Object.DestroyImmediate(old);
            }

            var grid = new GameObject("World").AddComponent<Grid>();
            _ground = CreateTilemap(grid, "Ground", -10, collide: false);
            _walls = CreateTilemap(grid, "Walls", 0, collide: true);
            _areas = new GameObject("Areas").transform;
            _doors = new GameObject("Doors").transform;
            _spawns = new GameObject("SpawnPoints").transform;

            PaintCity();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CityGen] City {CityW}×{CityH} tiles, interiors at x={InteriorX}");
        }

        // ---------------- Tiles ----------------

        static void LoadOrCreateTiles()
        {
            Directory.CreateDirectory(TileDir);
            Tile("Sidewalk", 0x9EA1A8, false);
            Tile("Road", 0x3F4249, false);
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

        // ---------------- Painting ----------------

        static Tilemap CreateTilemap(Grid grid, string name, int order, bool collide)
        {
            var go = new GameObject(name);
            go.transform.SetParent(grid.transform, false);
            var map = go.AddComponent<Tilemap>();
            go.AddComponent<TilemapRenderer>().sortingOrder = order;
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

            int interiorY = OY + 6;
            for (int bx = 0; bx < BlocksX; bx++)
            for (int by = 0; by < BlocksY; by++)
            {
                int x0 = bx * pitchX + Road + OX, y0 = by * pitchY + Road + OY;
                switch ((bx, by))
                {
                    case (1, 1): Plaza(x0, y0); break;
                    case (2, 1): Park(x0, y0); break;
                    case (0, 1): Enterable(x0, y0, "Café", 1, 10, 11, 16, 11, "FloorWood", CafeFurniture, ref interiorY); break;
                    case (3, 1): Enterable(x0, y0, "Office", 2, 20, 21, 24, 14, "FloorCarpet", OfficeFurniture, ref interiorY); break;
                    case (1, 2): Enterable(x0, y0, "Museum", 3, 30, 31, 28, 18, "FloorTile", MuseumFurniture, ref interiorY); break;
                    default: SmallBuildings(x0, y0); break;
                }
            }

            AddArea(Area.City, "City", new Rect(OX, OY, CityW, CityH));
        }

        static int BuildingY(int y0) => y0 + Pavement + FrontMargin;

        static void SmallBuildings(int x0, int y0)
        {
            int left = x0 + (BlockW - (SmallW * 2 + SmallGap)) / 2;
            FillW(left, BuildingY(y0), SmallW, BuildingH, "Building");
            FillW(left + SmallW + SmallGap, BuildingY(y0), SmallW, BuildingH, "Building");
        }

        static void Plaza(int x0, int y0)
        {
            FillG(x0 + Pavement, y0 + Pavement, BlockW - Pavement * 2, BlockH - Pavement * 2, "Plaza");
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
            FillG(x0 + Pavement, y0 + Pavement, BlockW - Pavement * 2, BlockH - Pavement * 2, "Grass");
            // Sparse trees: final tree art will be big, so keep at least 5 tiles between them.
            foreach (var (tx, ty) in new[] { (5, 5), (12, 9), (18, 5), (6, 14), (18, 14) })
                W(x0 + tx, y0 + ty, "Tree");
        }

        delegate void Furnish(int x, int y, int w, int h);

        static void Enterable(int x0, int y0, string name, int areaId, int streetDoorId, int insideDoorId,
            int iw, int ih, string floor, Furnish furnish, ref int interiorY)
        {
            // Exterior: one building centred in the block, door in the middle of its front (south) wall.
            int bx = x0 + (BlockW - EnterableW) / 2, by = BuildingY(y0);
            FillW(bx, by, EnterableW, BuildingH, "BuildingEnterable");
            int doorX = bx + EnterableW / 2;
            ClearW(doorX, by);
            G(doorX, by, "Door");

            // Interior, stacked north of the previous one east of the city.
            int ix = InteriorX, iy = interiorY;
            interiorY += ih + 8;

            FillG(ix, iy, iw, ih, floor);
            for (int x = ix; x < ix + iw; x++) { W(x, iy, "WallInterior"); W(x, iy + ih - 1, "WallInterior"); }
            for (int y = iy; y < iy + ih; y++) { W(ix, y, "WallInterior"); W(ix + iw - 1, y, "WallInterior"); }
            int innerDoorX = ix + iw / 2;
            ClearW(innerDoorX, iy);
            G(innerDoorX, iy, "Door");
            furnish(ix, iy, iw, ih);

            AddArea(areaId, name, new Rect(ix - 1, iy - 1, iw + 2, ih + 2));

            var street = AddDoor($"{name} (street)", doorX, by);
            var inside = AddDoor($"{name} (inside)", innerDoorX, iy);
            street.Configure(streetDoorId, Area.City, inside, new Vector2(0, -1.5f));
            inside.Configure(insideDoorId, areaId, street, new Vector2(0, 1.5f));
        }

        // Furniture keeps the entrance column (x + w/2) and the row in front of the door clear.

        static void CafeFurniture(int x, int y, int w, int h)
        {
            FillW(x + 1, y + h - 3, w - 2, 2, "Furniture");          // counter along the back
            foreach (var (tx, ty) in new[] { (3, 3), (11, 3), (3, 6), (5, 8), (11, 6) })
                FillW(x + tx, y + ty, 2, 1, "Furniture");              // tables
        }

        static void OfficeFurniture(int x, int y, int w, int h)
        {
            int split = x + 10;
            for (int yy = y + 1; yy < y + h - 1; yy++)
                if (yy < y + 5 || yy > y + 8) W(split, yy, "WallInterior"); // divider with a doorway
            foreach (var (tx, ty) in new[] { (2, 3), (2, 7), (2, 10), (6, 3), (6, 7), (6, 10), (15, 3), (19, 3), (15, 10), (19, 10) })
                FillW(x + tx, y + ty, 3, 1, "Furniture");              // desks
        }

        static void MuseumFurniture(int x, int y, int w, int h)
        {
            foreach (int split in new[] { x + 9, x + 19 })
                for (int yy = y + 1; yy < y + h - 1; yy++)
                    if (yy < y + 7 || yy > y + 10) W(split, yy, "WallInterior");
            foreach (var (tx, ty) in new[] { (3, 4), (6, 12), (3, 14), (12, 5), (16, 13), (23, 5), (25, 12), (22, 14) })
                W(x + tx, y + ty, "Furniture");                        // display pedestals
        }

        static void AddArea(int id, string name, Rect bounds)
        {
            var go = new GameObject($"Area: {name}");
            go.transform.SetParent(_areas, false);
            go.AddComponent<Area>().Configure(id, name, bounds);
        }

        static Door AddDoor(string name, int cellX, int cellY)
        {
            var go = new GameObject($"Door: {name}");
            go.transform.SetParent(_doors, false);
            go.transform.position = new Vector3(cellX + 0.5f, cellY + 0.5f, 0);
            return go.AddComponent<Door>();
        }

        // ---------------- Snapshot ----------------

        [MenuItem("Spy/Greybox/Save Map Snapshot")]
        public static void SaveSnapshot()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var rect = new Rect(OX - 2, OY - 2, InteriorX + 32 - (OX - 2), CityH + 4);
            const int ppu = 8;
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

            Directory.CreateDirectory("docs");
            File.WriteAllBytes("docs/m2-city-map.png", tex.EncodeToPNG());
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(rt);
            Debug.Log($"[CityGen] Snapshot saved to docs/m2-city-map.png ({w}×{h})");
        }
    }
}
