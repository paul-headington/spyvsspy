using System.IO;
using System.Linq;
using Spy.Gadgets;
using Spy.Networking;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace Spy.EditorTools
{
    /// <summary>
    /// Gadget content: imports the gadget icons and trap effect sprites in Resources/Gadgets, builds the dropped
    /// parcel network prefab (Resources/LootBag.prefab, also used for the fake parcel) and registers it, and gives the
    /// Player prefab its <see cref="PlayerTraps"/>.
    /// </summary>
    public static class GadgetContentBuilder
    {
        public const string ArtDir = "Assets/_Project/Resources/Gadgets/";
        public const string BagPrefabPath = "Assets/_Project/Resources/" + LootBag.ResourcePath + ".prefab";
        const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        const string NetworkPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";
        const int PixelsPerUnit = 256;

        [MenuItem("Spy/Content/Rebuild Gadget Content")]
        public static void EnsureContent()
        {
            ImportArt();
            var bag = EnsureBagPrefab();
            Register(bag);
            EnsurePlayerComponent();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Gadgets] {Gadgets.Gadgets.Count} gadgets, art in {ArtDir}, parcel prefab at {BagPrefabPath}");
        }

        static void ImportArt()
        {
            if (!Directory.Exists(ArtDir)) return;
            foreach (var file in Directory.GetFiles(ArtDir, "*.png"))
            {
                var path = file.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
                if (importer.textureType == TextureImporterType.Sprite && importer.mipmapEnabled &&
                    Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit)) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;   // 256 px icons are one tile across
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;                  // drawn small on the HUD
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        static GameObject EnsureBagPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BagPrefabPath);
            var root = existing != null ? PrefabUtility.LoadPrefabContents(BagPrefabPath) : new GameObject("LootBag");
            if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
            if (root.GetComponent<AreaMember>() == null) root.AddComponent<AreaMember>();
            var r = root.GetComponent<SpriteRenderer>();
            if (r == null) r = root.AddComponent<SpriteRenderer>();
            r.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "parcel.png");
            r.spriteSortPoint = SpriteSortPoint.Pivot;
            if (root.GetComponent<LootBag>() == null) root.AddComponent<LootBag>();
            PrefabUtility.SaveAsPrefabAsset(root, BagPrefabPath);
            if (existing != null) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(BagPrefabPath);
        }

        static void Register(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list == null) { Debug.LogError($"[Gadgets] No {NetworkPrefabsPath}"); return; }
            if (list.PrefabList.Any(p => p.Prefab == prefab)) return;
            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            Debug.Log("[Gadgets] Registered the parcel prefab as a network prefab");
        }

        static void EnsurePlayerComponent()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root.GetComponent<PlayerTraps>() == null)
            {
                root.AddComponent<PlayerTraps>();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
