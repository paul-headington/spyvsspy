using System.Collections.Generic;
using UnityEngine;

namespace Spy.Map
{
    /// <summary>
    /// A region of the world: the city, or one building interior. Interiors live in the same scene
    /// (off to the side of the city); players only receive network objects in their current area.
    /// </summary>
    public class Area : MonoBehaviour
    {
        public const int City = 0;

        static readonly Dictionary<int, Area> Registry = new();
        public static IReadOnlyCollection<Area> All => Registry.Values;

        [SerializeField] int id;
        [SerializeField] string displayName = "Area";
        [SerializeField] Rect bounds = new(-10, -10, 20, 20);

        public int Id => id;
        public string DisplayName => displayName;
        /// <summary>World-space rectangle the camera is kept inside.</summary>
        public Rect Bounds => bounds;

        void OnEnable() => Registry[id] = this;

        void OnDisable()
        {
            if (Registry.TryGetValue(id, out var a) && a == this) Registry.Remove(id);
        }

        public static Area Get(int areaId) => Registry.TryGetValue(areaId, out var a) ? a : null;

        public static string NameOf(int areaId) => Get(areaId)?.DisplayName ?? $"Area {areaId}";

        /// <summary>The area whose bounds contain a point; interiors take priority over the city.</summary>
        public static int FindAt(Vector2 position)
        {
            int found = City;
            foreach (var a in Registry.Values)
            {
                if (!a.bounds.Contains(position)) continue;
                if (a.id != City) return a.id;
                found = City;
            }
            return found;
        }

        /// <summary>Editor/builder setup.</summary>
        public void Configure(int areaId, string name, Rect worldBounds)
        {
            id = areaId;
            displayName = name;
            bounds = worldBounds;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = id == City ? new Color(0.3f, 0.8f, 1f, 0.6f) : new Color(1f, 0.8f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
