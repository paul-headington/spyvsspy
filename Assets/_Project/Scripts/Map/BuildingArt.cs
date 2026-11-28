using Spy.Player;
using UnityEngine;

namespace Spy.Map
{
    /// <summary>
    /// A building's sprite, drawn over its collision footprint. Its pivot is the front (south) edge,
    /// so with Y-sorting players in front draw over it and players behind draw under it.
    /// When the local player walks behind it, the building fades so they're never hidden.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class BuildingArt : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] float hiddenAlpha = 0.4f;
        [SerializeField] float fadeSpeed = 6f;
        [Tooltip("Opaque part of the sprite relative to the pivot (sprite bounds include transparent padding).")]
        [SerializeField] Rect localVisibleRect = new(-3, 0, 6, 6);

        SpriteRenderer _renderer;

        /// <summary>Current opacity (1 = solid).</summary>
        public float Alpha => _renderer != null ? _renderer.color.a : 1f;

        /// <summary>World-space rectangle of the building's visible pixels.</summary>
        public Rect VisibleBounds => new(localVisibleRect.position + (Vector2)transform.position, localVisibleRect.size);

        /// <summary>Editor/generator setup.</summary>
        public void Configure(Rect visibleRectRelativeToPivot) => localVisibleRect = visibleRectRelativeToPivot;

        void Awake() => _renderer = GetComponent<SpriteRenderer>();

        void LateUpdate()
        {
            float target = LocalPlayerIsBehind() ? hiddenAlpha : 1f;
            var c = _renderer.color;
            if (Mathf.Approximately(c.a, target)) return;
            c.a = Mathf.MoveTowards(c.a, target, fadeSpeed * Time.deltaTime);
            _renderer.color = c;
        }

        bool LocalPlayerIsBehind()
        {
            var player = PlayerTravel.Local;
            if (player == null) return false;

            Vector2 p = player.transform.position;
            var b = VisibleBounds;
            // Behind = north of the building's front edge (its pivot) and under its artwork. Strictly inside horizontally,
            // so walking up an alley beside a building doesn't fade it.
            return p.y > transform.position.y && p.y < b.yMax + 0.3f && p.x > b.xMin + 0.2f && p.x < b.xMax - 0.2f;
        }
    }
}
