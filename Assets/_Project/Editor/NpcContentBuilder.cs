using System.Linq;
using Spy.Appearance;
using Spy.Networking;
using Spy.NPC;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace Spy.EditorTools
{
    /// <summary>
    /// Builds the NPC prefab (a pedestrian: host-simulated, server-authoritative NetworkTransform, area-filtered, wearing
    /// a townsfolk look from the shared library) and registers it as a network prefab.
    /// </summary>
    public static class NpcContentBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Npc.prefab";
        const string NetworkPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";

        /// <summary>Same feet offset as the player (whose root is its collider's centre).</summary>
        const float FeetY = -0.4f;

        [MenuItem("Spy/Content/Rebuild NPC Prefab")]
        public static void RebuildFromMenu() => EnsurePrefab();

        public static GameObject EnsurePrefab()
        {
            var library = AssetDatabase.LoadAssetAtPath<CharacterLibrary>(CharacterContentBuilder.LibraryPath);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var root = existing != null ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("Npc");

            if (root.GetComponent<NetworkObject>() == null) root.AddComponent<NetworkObject>();
            var nt = root.GetComponent<NetworkTransform>();
            if (nt == null) nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;   // the host walks them
            nt.SyncPositionZ = false;
            nt.SyncRotAngleX = nt.SyncRotAngleY = nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;
            if (root.GetComponent<AreaMember>() == null) root.AddComponent<AreaMember>();
            if (root.GetComponent<NpcAgent>() == null) root.AddComponent<NpcAgent>();

            var bodyT = root.transform.Find("Body");
            if (bodyT == null)
            {
                bodyT = new GameObject("Body").transform;
                bodyT.SetParent(root.transform, false);
            }
            bodyT.localPosition = new Vector3(0, FeetY, 0);
            var body = bodyT.GetComponent<SpriteRenderer>();
            if (body == null) body = bodyT.gameObject.AddComponent<SpriteRenderer>();
            body.sprite = library != null && library.Count > 0 ? library.looks[0].front : null;
            body.sortingOrder = 0;
            body.spriteSortPoint = SpriteSortPoint.Pivot;   // Y-sorted by the feet, like players and buildings

            var appearance = root.GetComponent<CharacterAppearance>();
            if (appearance == null) appearance = root.AddComponent<CharacterAppearance>();
            appearance.Configure(library, body, null);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (existing != null) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Register(prefab);
            return prefab;
        }

        static void Register(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list == null) { Debug.LogError($"[NPC] No {NetworkPrefabsPath}"); return; }
            if (list.PrefabList.Any(p => p.Prefab == prefab)) return;
            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
            Debug.Log("[NPC] Registered the NPC prefab as a network prefab");
        }
    }
}
