using System.IO;
using System.Linq;
using Spy.Appearance;
using UnityEditor;
using UnityEngine;

namespace Spy.EditorTools
{
    /// <summary>
    /// Builds the townsfolk character library from <c>Art/Characters/&lt;look&gt;/{front,side,back}.png</c> (cut from
    /// turnaround sheets by tools/cut-character-views.py), sets their import settings, and wires the Player prefab:
    /// body sprite on the feet, your-own-player ring, and <see cref="CharacterAppearance"/>.
    /// </summary>
    public static class CharacterContentBuilder
    {
        const string ArtDir = "Assets/_Project/Art/Characters/";
        public const string LibraryPath = "Assets/_Project/ScriptableObjects/CharacterLibrary.asset";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        /// <summary>Must match tools/cut-character-views.py: 256×400 canvas, feet 8 px above the bottom.</summary>
        const float PixelsPerTile = 220f, CanvasHeight = 400f, FootMargin = 8f;
        /// <summary>The player's collider is a 0.4-radius circle on its centre; feet stand at its bottom.</summary>
        const float FeetY = -0.4f;

        [MenuItem("Spy/Content/Rebuild Character Library")]
        public static void RebuildFromMenu() => EnsureContent();

        public static void EnsureContent()
        {
            var looks = Directory.GetDirectories(ArtDir).Select(Path.GetFileName).OrderBy(n => n)
                .Where(n => new[] { "front", "side", "back" }.All(v => File.Exists($"{ArtDir}{n}/{v}.png")))
                .Select(n => new CharacterLook
                {
                    name = n,
                    front = ImportView($"{ArtDir}{n}/front.png"),
                    side = ImportView($"{ArtDir}{n}/side.png"),
                    back = ImportView($"{ArtDir}{n}/back.png"),
                }).ToArray();

            var library = AssetDatabase.LoadAssetAtPath<CharacterLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<CharacterLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.looks = looks;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            // Saving re-imports the asset; load it again before referencing it from the prefab.
            library = AssetDatabase.LoadAssetAtPath<CharacterLibrary>(LibraryPath);

            WirePlayer(library);
            Debug.Log($"[Characters] Library: {looks.Length} looks ({string.Join(", ", looks.Select(l => l.name))})");
        }

        static Sprite ImportView(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerTile;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, FootMargin / CanvasHeight);   // on the feet
            settings.spriteMeshType = SpriteMeshType.Tight;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void WirePlayer(CharacterLibrary library)
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            var body = root.transform.Find("Body").GetComponent<SpriteRenderer>();
            body.transform.localPosition = new Vector3(0, FeetY, 0);
            body.transform.localScale = Vector3.one;
            body.color = Color.white;
            body.sprite = library.looks.Length > 0 ? library.looks[0].front : null;
            body.sortingOrder = 0;
            body.spriteSortPoint = SpriteSortPoint.Pivot;   // Y-sorted by the feet

            var ringT = root.transform.Find("OwnRing");
            if (ringT == null)
            {
                ringT = new GameObject("OwnRing").transform;
                ringT.SetParent(root.transform, false);
            }
            ringT.localPosition = new Vector3(0, FeetY, 0);
            ringT.localScale = new Vector3(1.15f, 0.5f, 1f);
            var ring = ringT.GetComponent<SpriteRenderer>();
            if (ring == null) ring = ringT.gameObject.AddComponent<SpriteRenderer>();
            ring.sortingOrder = -4;     // on the ground, under every character
            ring.enabled = false;       // switched on for the owner only

            var appearance = root.GetComponent<CharacterAppearance>();
            if (appearance == null) appearance = root.AddComponent<CharacterAppearance>();
            appearance.Configure(library, body, ring);
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
