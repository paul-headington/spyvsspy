using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Gadgets
{
    /// <summary>
    /// A parcel lying in the street: the items a spy dropped when a trap got them, free for anyone to grab. Or a fake
    /// parcel left as a lure, which looks exactly the same (only the host knows which is which).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class LootBag : NetworkBehaviour
    {
        public const string ResourcePath = "LootBag";   // Resources/LootBag.prefab

        static readonly Dictionary<int, LootBag> Registry = new();
        public static IReadOnlyCollection<LootBag> All => Registry.Values;

        public readonly NetworkVariable<int> Id = new(-1);

        public Vector2 Position => transform.position;

        public override void OnNetworkSpawn()
        {
            var r = GetComponent<SpriteRenderer>();
            if (r.sprite == null) r.sprite = Gadgets.Sprite("parcel");
            r.spriteSortPoint = SpriteSortPoint.Pivot;
            transform.localScale = Vector3.one * 0.55f;
            Id.OnValueChanged += OnIdChanged;
            if (Id.Value >= 0) Registry[Id.Value] = this;
        }

        public override void OnNetworkDespawn()
        {
            Id.OnValueChanged -= OnIdChanged;
            if (Id.Value >= 0 && Registry.TryGetValue(Id.Value, out var b) && b == this) Registry.Remove(Id.Value);
        }

        void OnIdChanged(int before, int now)
        {
            if (before >= 0 && Registry.TryGetValue(before, out var b) && b == this) Registry.Remove(before);
            if (now >= 0) Registry[now] = this;
        }

        public static LootBag Get(int id) => Registry.TryGetValue(id, out var b) ? b : null;

        /// <summary>The nearest bag you can see within range, in your area.</summary>
        public static LootBag Nearest(Vector2 position, int area, float range)
        {
            LootBag best = null;
            float bestD = range;
            foreach (var b in Registry.Values)
            {
                if (b == null || !b.IsSpawned) continue;
                if (b.TryGetComponent(out Networking.AreaMember m) && (m.CurrentArea != area || !m.IsVisibleLocally)) continue;
                float d = Vector2.Distance(position, b.Position);
                if (d <= bestD) { bestD = d; best = b; }
            }
            return best;
        }
    }
}
