using System.Collections.Generic;
using Spy.Core;
using UnityEngine;

namespace Spy.Missions
{
    /// <summary>
    /// A public place where a mission step happens: the Museum vault, the Office top-floor window, the substation.
    /// Which spy needs which site is secret; the sites themselves are landmarks anyone can walk to.
    /// Optionally shows its marker only while a world flag holds (the VIP), or changes colour once one does (the
    /// blown vault).
    /// </summary>
    public class MissionSite : MonoBehaviour
    {
        public const float UseRange = 1.5f;

        static readonly Dictionary<string, MissionSite> Registry = new();
        public static IReadOnlyCollection<MissionSite> All => Registry.Values;

        [SerializeField] string key;
        [SerializeField] int areaId;
        [SerializeField] string displayName = "Site";
        [SerializeField] SpriteRenderer marker;
        [Tooltip("Marker only shown while this flag holds (None = always).")]
        [SerializeField] WorldFlags showWhen = WorldFlags.None;
        [Tooltip("Marker turns altColor once this flag holds.")]
        [SerializeField] WorldFlags altWhen = WorldFlags.None;
        [SerializeField] Color altColor = new(0.15f, 0.12f, 0.12f, 0.9f);

        Color _baseColor;

        public string Key => key;
        public int AreaId => areaId;
        public string DisplayName => displayName;
        public Vector2 Position => transform.position;

        void Awake()
        {
            if (marker != null)
            {
                if (marker.sprite == null) marker.sprite = PlaceholderSprites.Circle;
                _baseColor = marker.color;
            }
        }

        void OnEnable()
        {
            Registry[key] = this;
            WorldState.Changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            if (Registry.TryGetValue(key, out var s) && s == this) Registry.Remove(key);
            WorldState.Changed -= Refresh;
        }

        void Refresh()
        {
            if (marker == null || !Application.isPlaying) return;
            marker.enabled = showWhen == WorldFlags.None || WorldState.HasLocal(showWhen);
            marker.color = WorldState.HasLocal(altWhen) ? altColor : _baseColor;
        }

        public static MissionSite Get(string siteKey) =>
            !string.IsNullOrEmpty(siteKey) && Registry.TryGetValue(siteKey, out var s) ? s : null;

        public static string NameOf(string siteKey) => Get(siteKey)?.DisplayName ?? siteKey;

        /// <summary>Editor/builder setup.</summary>
        public void Configure(string siteKey, int area, string name, SpriteRenderer markerRenderer,
            WorldFlags show = WorldFlags.None, WorldFlags alt = WorldFlags.None)
        {
            key = siteKey;
            areaId = area;
            displayName = name;
            marker = markerRenderer;
            showWhen = show;
            altWhen = alt;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, UseRange);
        }
    }
}
