using System.Collections.Generic;
using Spy.Core;
using UnityEngine;

namespace Spy.Missions
{
    /// <summary>
    /// A public landmark where spies deliver items. Every spy is assigned one in secret; standing at yours and
    /// pressing Use banks everything you carry for your mission.
    /// </summary>
    public class DropPoint : MonoBehaviour
    {
        public const float UseRange = 1.5f;

        static readonly Dictionary<int, DropPoint> Registry = new();
        public static IReadOnlyCollection<DropPoint> All => Registry.Values;

        [SerializeField] int id;
        [SerializeField] int areaId;
        [SerializeField] string displayName = "Drop point";
        [SerializeField] SpriteRenderer marker;

        public int Id => id;
        public int AreaId => areaId;
        public string DisplayName => displayName;
        public Vector2 Position => transform.position;

        void Awake()
        {
            if (marker != null && marker.sprite == null) marker.sprite = PlaceholderSprites.Circle;
        }

        void OnEnable() => Registry[id] = this;

        void OnDisable()
        {
            if (Registry.TryGetValue(id, out var d) && d == this) Registry.Remove(id);
        }

        public static DropPoint Get(int dropPointId) => Registry.TryGetValue(dropPointId, out var d) ? d : null;

        public static string NameOf(int dropPointId) => Get(dropPointId)?.DisplayName ?? "?";

        /// <summary>Editor/builder setup.</summary>
        public void Configure(int dropPointId, int area, string name, SpriteRenderer markerRenderer)
        {
            id = dropPointId;
            areaId = area;
            displayName = name;
            marker = markerRenderer;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.9f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, UseRange);
        }
    }
}
