using System.Collections.Generic;
using UnityEngine;

namespace Spy.Items
{
    /// <summary>
    /// Somewhere an item can be hidden (a dumpster, a desk, a display case). Only a marker: what's inside lives on
    /// the host (<see cref="Spy.Missions.MatchManager"/>), and a client learns it only by searching.
    /// </summary>
    public class HidingSpot : MonoBehaviour
    {
        public const float UseRange = 1.3f;

        static readonly Dictionary<int, HidingSpot> Registry = new();
        public static IReadOnlyCollection<HidingSpot> All => Registry.Values;

        [SerializeField] int id;
        [SerializeField] int areaId;
        [Tooltip("What it is, for the prompt: \"Search dumpster\".")]
        [SerializeField] string label = "crate";
        [Tooltip("Where it is, for mission hints: \"inside the Café\", \"an alley (north, far west)\".")]
        [SerializeField] string hint = "somewhere in town";

        public int Id => id;
        public int AreaId => areaId;
        public string Label => label;
        public string Hint => hint;
        public Vector2 Position => transform.position;

        void OnEnable() => Registry[id] = this;

        void OnDisable()
        {
            if (Registry.TryGetValue(id, out var s) && s == this) Registry.Remove(id);
        }

        public static HidingSpot Get(int spotId) => Registry.TryGetValue(spotId, out var s) ? s : null;

        /// <summary>Nearest spot in an area within range, or null.</summary>
        public static HidingSpot Nearest(Vector2 position, int inArea, float range = UseRange)
        {
            HidingSpot best = null;
            float bestDist = range;
            foreach (var s in Registry.Values)
            {
                if (s.areaId != inArea) continue;
                float d = Vector2.Distance(position, s.Position);
                if (d <= bestDist) { bestDist = d; best = s; }
            }
            return best;
        }

        /// <summary>Editor/builder setup.</summary>
        public void Configure(int spotId, int area, string what, string where)
        {
            id = spotId;
            areaId = area;
            label = what;
            hint = where;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, UseRange);
        }
    }
}
