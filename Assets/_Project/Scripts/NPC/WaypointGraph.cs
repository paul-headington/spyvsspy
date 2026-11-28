using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spy.NPC
{
    /// <summary>
    /// The routes pedestrians walk: points on the pavements, crossings and open spaces, joined by straight edges that
    /// are known to be walkable. Built by the city generator; NPCs plan with <see cref="FindPath"/> (A*).
    /// </summary>
    public class WaypointGraph : MonoBehaviour
    {
        public enum Spot : byte
        {
            /// <summary>Just a point on the way.</summary>
            Path,
            /// <summary>In front of a shop window: a good place to stop and look (facing the building).</summary>
            Window,
            /// <summary>Somewhere to hang about for a while (the plaza, the park).</summary>
            Hangout,
        }

        [Serializable]
        public struct Node
        {
            public Vector2 position;
            public Spot spot;
        }

        [SerializeField] List<Node> nodes = new();
        [SerializeField] List<Vector2Int> edges = new();

        List<int>[] _adjacency;

        public static WaypointGraph Instance { get; private set; }
        public int Count => nodes.Count;
        public IReadOnlyList<Node> Nodes => nodes;
        public IReadOnlyList<Vector2Int> Edges => edges;
        public Vector2 Position(int i) => nodes[i].position;
        public Spot SpotAt(int i) => nodes[i].spot;

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        List<int>[] Adjacency()
        {
            if (_adjacency != null && _adjacency.Length == nodes.Count) return _adjacency;
            _adjacency = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) _adjacency[i] = new List<int>();
            foreach (var e in edges)
            {
                _adjacency[e.x].Add(e.y);
                _adjacency[e.y].Add(e.x);
            }
            return _adjacency;
        }

        public IReadOnlyList<int> Neighbours(int i) => Adjacency()[i];

        public int Nearest(Vector2 position)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float d = (nodes[i].position - position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Shortest route between two nodes (A*, straight-line heuristic), or null if unreachable.</summary>
        public List<int> FindPath(int from, int to)
        {
            if (from < 0 || to < 0 || from >= nodes.Count || to >= nodes.Count) return null;
            var adj = Adjacency();
            var cost = new Dictionary<int, float> { [from] = 0f };
            var came = new Dictionary<int, int>();
            var open = new List<(float f, int node)> { (Distance(from, to), from) };
            var closed = new HashSet<int>();

            while (open.Count > 0)
            {
                int bi = 0;
                for (int i = 1; i < open.Count; i++) if (open[i].f < open[bi].f) bi = i;
                int current = open[bi].node;
                open.RemoveAt(bi);
                if (current == to) return Rebuild(came, to);
                if (!closed.Add(current)) continue;

                foreach (int next in adj[current])
                {
                    if (closed.Contains(next)) continue;
                    float g = cost[current] + Distance(current, next);
                    if (cost.TryGetValue(next, out var known) && known <= g) continue;
                    cost[next] = g;
                    came[next] = current;
                    open.Add((g + Distance(next, to), next));
                }
            }
            return null;
        }

        float Distance(int a, int b) => Vector2.Distance(nodes[a].position, nodes[b].position);

        static List<int> Rebuild(Dictionary<int, int> came, int end)
        {
            var path = new List<int> { end };
            while (came.TryGetValue(path[^1], out var prev)) path.Add(prev);
            path.Reverse();
            return path;
        }

        // ---------- Building (city generator) ----------

        public void Clear()
        {
            nodes.Clear();
            edges.Clear();
            _adjacency = null;
        }

        public int AddNode(Vector2 position, Spot spot = Spot.Path)
        {
            // Reuse a node already at this spot, so routes built separately join up.
            for (int i = 0; i < nodes.Count; i++)
                if ((nodes[i].position - position).sqrMagnitude < 0.01f)
                {
                    if (spot != Spot.Path) nodes[i] = new Node { position = position, spot = spot };
                    return i;
                }
            nodes.Add(new Node { position = position, spot = spot });
            _adjacency = null;
            return nodes.Count - 1;
        }

        public void Connect(int a, int b)
        {
            if (a == b) return;
            var e = new Vector2Int(Mathf.Min(a, b), Mathf.Max(a, b));
            if (!edges.Contains(e)) edges.Add(e);
            _adjacency = null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.7f);
            foreach (var e in edges) Gizmos.DrawLine(nodes[e.x].position, nodes[e.y].position);
            foreach (var n in nodes)
            {
                Gizmos.color = n.spot == Spot.Window ? Color.yellow : n.spot == Spot.Hangout ? Color.green : Color.cyan;
                Gizmos.DrawSphere(n.position, 0.15f);
            }
        }
    }
}
