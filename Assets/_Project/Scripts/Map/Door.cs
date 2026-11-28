using System.Collections.Generic;
using UnityEngine;

namespace Spy.Map
{
    /// <summary>
    /// One side of a doorway between two areas (e.g. a café's street door and its interior door).
    /// Using it moves the player to the linked door's arrival point.
    /// </summary>
    public class Door : MonoBehaviour
    {
        public const float UseRange = 1.25f;

        static readonly Dictionary<int, Door> Registry = new();
        public static IReadOnlyCollection<Door> All => Registry.Values;

        [SerializeField] int id;
        [SerializeField] int areaId;
        [SerializeField] Door target;
        [Tooltip("Where someone arriving through this door appears, relative to the door.")]
        [SerializeField] Vector2 arrivalOffset = new(0, -1.2f);

        public int Id => id;
        public int AreaId => areaId;
        public Door Target => target;
        public Vector2 Position => transform.position;
        public Vector2 ArrivalPoint => (Vector2)transform.position + arrivalOffset;

        /// <summary>Prompt text, e.g. "Enter Café" or "Exit to City".</summary>
        public string Prompt =>
            target == null ? "Locked" :
            target.areaId == Area.City ? "Exit to street" : $"Enter {Area.NameOf(target.areaId)}";

        void OnEnable() => Registry[id] = this;

        void OnDisable()
        {
            if (Registry.TryGetValue(id, out var d) && d == this) Registry.Remove(id);
        }

        public static Door Get(int doorId) => Registry.TryGetValue(doorId, out var d) ? d : null;

        /// <summary>Nearest door in an area within use range, or null.</summary>
        public static Door Nearest(Vector2 position, int inArea, float range = UseRange)
        {
            Door best = null;
            float bestDist = range;
            foreach (var d in Registry.Values)
            {
                if (d.areaId != inArea) continue;
                float dist = Vector2.Distance(position, d.Position);
                if (dist <= bestDist) { bestDist = dist; best = d; }
            }
            return best;
        }

        /// <summary>Editor/builder setup.</summary>
        public void Configure(int doorId, int area, Door linked, Vector2 offset)
        {
            id = doorId;
            areaId = area;
            target = linked;
            arrivalOffset = offset;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, UseRange);
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(ArrivalPoint, 0.15f);
            if (target != null)
            {
                Gizmos.color = new Color(1, 1, 0, 0.3f);
                Gizmos.DrawLine(transform.position, target.transform.position);
            }
        }
    }
}
