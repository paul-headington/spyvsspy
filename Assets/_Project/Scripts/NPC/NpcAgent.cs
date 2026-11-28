using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Spy.NPC
{
    /// <summary>
    /// A pedestrian, simulated on the host and synced by a server-authoritative NetworkTransform (clients only receive
    /// NPCs in their own area, via AreaMember).
    ///
    /// Each NPC picks somewhere to go on the <see cref="WaypointGraph"/>, walks the A* route at its own pace in its own
    /// lane of the pavement, keeps a little space from other pedestrians, and stops when it gets there: a moment at an
    /// ordinary point, a few seconds at a shop window, longer in the plaza or park. Then it picks somewhere new.
    /// NPCs have no colliders, so they never block players.
    /// </summary>
    public class NpcAgent : NetworkBehaviour
    {
        public static readonly List<NpcAgent> All = new();

        public enum State : byte { Waiting, Walking }

        [SerializeField] float minSpeed = 2.4f;
        [SerializeField] float maxSpeed = 3.4f;
        [Tooltip("How far either side of the route's centre line this NPC walks.")]
        [SerializeField] float maxLane = 0.35f;
        [Tooltip("Personal space kept from other pedestrians.")]
        [SerializeField] float personalSpace = 0.7f;
        [Tooltip("Furthest destination picked, in tiles (keeps trips varied and short).")]
        [SerializeField] float maxTrip = 45f;

        public State Current { get; private set; } = State.Waiting;
        public float Speed => _speed;
        public int Destination => _path != null && _path.Count > 0 ? _path[^1] : _node;
        public IReadOnlyList<int> Route => _path;
        /// <summary>Host: how many trips this NPC has finished (for tests and tuning).</summary>
        public int TripsCompleted { get; private set; }

        float _speed, _lane, _waitUntil;
        int _node = -1;                 // the node we're at, or last passed
        List<int> _path;
        int _pathIndex;

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (!IsServer) return;
            _speed = Random.Range(minSpeed, maxSpeed);
            _lane = Random.Range(-maxLane, maxLane);
            var graph = WaypointGraph.Instance;
            if (graph != null) _node = graph.Nearest(transform.position);
            _waitUntil = Time.time + Random.Range(0f, 3f);
        }

        public override void OnNetworkDespawn() => All.Remove(this);

        /// <summary>Host: tuning hook (tests speed NPCs up).</summary>
        public void SetSpeed(float speed) => _speed = speed;

        void Update()
        {
            if (!IsServer || !IsSpawned) return;
            var graph = WaypointGraph.Instance;
            if (graph == null || graph.Count < 2 || _node < 0) return;

            if (Current == State.Waiting)
            {
                if (Time.time >= _waitUntil) PlanTrip(graph);
                return;
            }
            Walk(graph, Time.deltaTime);
        }

        void PlanTrip(WaypointGraph graph)
        {
            Vector2 here = graph.Position(_node);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int dest = Random.Range(0, graph.Count);
                if (dest == _node || Vector2.Distance(here, graph.Position(dest)) > maxTrip) continue;
                var path = graph.FindPath(_node, dest);
                if (path == null || path.Count < 2) continue;
                _path = path;
                _pathIndex = 1;
                Current = State.Walking;
                return;
            }
            _waitUntil = Time.time + 1f; // nowhere suitable this time; try again shortly
        }

        void Walk(WaypointGraph graph, float dt)
        {
            Vector2 from = graph.Position(_path[_pathIndex - 1]);
            Vector2 to = graph.Position(_path[_pathIndex]);
            Vector2 dir = (to - from).sqrMagnitude > 1e-6f ? (to - from).normalized : Vector2.zero;
            // Keep to our own lane: offset to the right of the direction of travel, like people on a pavement.
            Vector2 target = to + new Vector2(dir.y, -dir.x) * _lane;

            Vector2 pos = transform.position;
            Vector2 step = Vector2.MoveTowards(pos, target, _speed * dt) - pos;
            pos += step + Separation(pos) * dt;
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);

            if (Vector2.Distance(pos, target) > 0.2f) return;
            _node = _path[_pathIndex];
            _pathIndex++;
            if (_pathIndex < _path.Count) return;

            // Arrived: stop for a while, depending on where we are.
            Current = State.Waiting;
            TripsCompleted++;
            _path = null;
            _waitUntil = Time.time + graph.SpotAt(_node) switch
            {
                WaypointGraph.Spot.Window => Random.Range(2f, 6f),
                WaypointGraph.Spot.Hangout => Random.Range(4f, 12f),
                _ => Random.Range(0.3f, 2f),
            };
        }

        /// <summary>A gentle push away from pedestrians closer than our personal space.</summary>
        Vector2 Separation(Vector2 pos)
        {
            Vector2 push = Vector2.zero;
            foreach (var other in All)
            {
                if (other == this) continue;
                Vector2 away = pos - (Vector2)other.transform.position;
                float d = away.magnitude;
                if (d >= personalSpace || d < 1e-4f) continue;
                push += away / d * (personalSpace - d) * 2f;
            }
            return Vector2.ClampMagnitude(push, 1.2f);
        }
    }
}
