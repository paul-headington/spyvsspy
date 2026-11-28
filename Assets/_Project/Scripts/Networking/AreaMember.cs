using Spy.Map;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Networking
{
    /// <summary>
    /// Puts a networked object (player, and later items, NPCs, traps) in an <see cref="Area"/>.
    /// The host uses it to decide which clients receive the object.
    /// </summary>
    public class AreaMember : NetworkBehaviour
    {
        [Tooltip("Seconds to wait for a travelling object to reach its new area before showing it anyway.")]
        [SerializeField] float arrivalTimeout = 3f;

        public readonly NetworkVariable<int> AreaId = new(Area.City);

        /// <summary>Host: true while moving between areas; hidden from everyone but its owner until it arrives.</summary>
        public bool InTransit { get; private set; }

        /// <summary>Whether this object is drawn on this machine (the host can't network-hide from itself).</summary>
        public bool IsVisibleLocally { get; private set; } = true;

        public int CurrentArea => IsSpawned ? AreaId.Value : Area.FindAt(transform.position);

        float _transitUntil;
        Renderer[] _renderers;

        void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            // Evaluated by the host when the object spawns and when new clients connect.
            NetworkObject.CheckObjectVisibility = clientId => AreaVisibility.ShouldSee(clientId, this);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            AreaId.Value = Area.FindAt(transform.position);
            AreaVisibility.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer) AreaVisibility.Unregister(this);
        }

        internal bool IsPlayerObjectOf(ulong clientId) => NetworkObject.IsPlayerObject && OwnerClientId == clientId;

        /// <summary>
        /// Host: move this object to another area. It's hidden from other clients until its position
        /// is actually inside the new area, so nobody sees it slide across the map.
        /// </summary>
        public void ServerChangeArea(int newArea)
        {
            if (!IsServer) return;
            AreaId.Value = newArea;
            InTransit = true;
            _transitUntil = Time.time + arrivalTimeout;
            AreaVisibility.Refresh();
        }

        void Update()
        {
            if (IsServer && InTransit)
            {
                var area = Area.Get(AreaId.Value);
                bool arrived = area == null || area.Bounds.Contains(transform.position);
                if (arrived || Time.time > _transitUntil)
                {
                    InTransit = false;
                    AreaVisibility.Refresh();
                }
            }
        }

        void LateUpdate()
        {
            // On the host, hide (visually) anything outside the local player's area.
            bool visible = true;
            bool isLocalPlayer = NetworkObject.IsPlayerObject && IsOwner;
            if (IsSpawned && IsServer && !isLocalPlayer)
            {
                var local = NetworkManager.LocalClient?.PlayerObject;
                int localArea = local != null && local.TryGetComponent(out AreaMember lm) ? lm.CurrentArea : Area.City;
                visible = !InTransit && CurrentArea == localArea;
            }

            if (visible == IsVisibleLocally) return;
            IsVisibleLocally = visible;
            foreach (var r in _renderers) if (r != null) r.enabled = visible;
        }
    }
}
