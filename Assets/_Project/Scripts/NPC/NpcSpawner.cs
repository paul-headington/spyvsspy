using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace Spy.NPC
{
    /// <summary>Host-only: fills the city with pedestrians at random route points when the Game scene starts.</summary>
    public class NpcSpawner : MonoBehaviour
    {
        [SerializeField] NetworkObject npcPrefab;
        [SerializeField] int count = 20;

        public int Count { get => count; set => count = value; }

        void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || npcPrefab == null) return;
            var graph = WaypointGraph.Instance;
            if (graph == null || graph.Count == 0)
            {
                Debug.LogWarning("[NPC] No route graph in the scene; no pedestrians spawned");
                return;
            }

            // Spread them out: distinct route points, in random order.
            var points = Enumerable.Range(0, graph.Count).OrderBy(_ => Random.value).ToList();
            for (int i = 0; i < count; i++)
            {
                var pos = graph.Position(points[i % points.Count]);
                var npc = Instantiate(npcPrefab, new Vector3(pos.x, pos.y, 0), Quaternion.identity);
                npc.name = $"NPC {i + 1}";
                npc.Spawn(destroyWithScene: true);
            }
            Debug.Log($"[NPC] Spawned {count} pedestrians on {graph.Count} route points");
        }
    }
}
