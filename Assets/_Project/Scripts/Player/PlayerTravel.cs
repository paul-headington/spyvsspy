using Spy.Core;
using Spy.Map;
using Spy.Networking;
using Spy.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Spy.Player
{
    /// <summary>
    /// Using doors between areas. The owner presses Use [E] near a door (via PlayerInteract), the screen fades out,
    /// the host validates and moves the player to the linked door, and the camera switches area.
    /// </summary>
    public class PlayerTravel : NetworkBehaviour
    {
        public static PlayerTravel Local { get; private set; }

        [SerializeField] float fadeSeconds = 0.25f;
        [SerializeField] float useCooldown = 0.75f;

        public Door NearDoor { get; private set; }

        AreaMember _area;
        Rigidbody2D _rb;
        NetworkTransform _netTransform;
        float _nextUseTime;
        bool _waitingForHost;
        float _waitTimeout;
        double _serverNextUse;

        void Awake()
        {
            _area = GetComponent<AreaMember>();
            _rb = GetComponent<Rigidbody2D>();
            _netTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            Local = this;
            // The Use key lives in PlayerInteract, which calls TryUseDoor when a door is the nearest target.
            UpdateCameraBounds(snap: true);
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
        }

        void Update()
        {
            if (!IsOwner) return;
            NearDoor = _waitingForHost ? null : Door.Nearest(transform.position, _area.CurrentArea);

            if (_waitingForHost && Time.unscaledTime > _waitTimeout)
            {
                _waitingForHost = false;
                ScreenFader.FadeIn(fadeSeconds);
            }
        }

        // ---------- Owner ----------

        public void TryUseDoor()
        {
            if (!IsOwner || _waitingForHost || Time.unscaledTime < _nextUseTime || NearDoor == null) return;
            _nextUseTime = Time.unscaledTime + useCooldown;
            _waitingForHost = true;
            _waitTimeout = Time.unscaledTime + 2f;

            var door = NearDoor;
            ScreenFader.FadeOut(fadeSeconds, () => UseDoorRpc(door.Id));
        }

        [Rpc(SendTo.Server)]
        void UseDoorRpc(int doorId, RpcParams p = default)
        {
            if (p.Receive.SenderClientId != OwnerClientId) return;
            if (!ServerTryUseDoor(doorId, out _)) RejectedRpc();
        }

        [Rpc(SendTo.Owner)]
        void RejectedRpc()
        {
            _waitingForHost = false;
            ScreenFader.FadeIn(fadeSeconds);
        }

        [Rpc(SendTo.Owner)]
        void ArriveRpc(Vector2 position)
        {
            _rb.linearVelocity = Vector2.zero;
            _rb.position = position;
            _netTransform.Teleport(position, transform.rotation, transform.localScale);
            UpdateCameraBounds(snap: true);
            _waitingForHost = false;
            ScreenFader.FadeIn(fadeSeconds);
        }

        void UpdateCameraBounds(bool snap)
        {
            if (Camera.main == null || !Camera.main.TryGetComponent(out CameraFollow follow)) return;
            var area = Area.Get(Area.FindAt(transform.position));
            follow.Bounds = area != null ? area.Bounds : (Rect?)null;
            if (snap) follow.SnapToTarget();
        }

        // ---------- Host ----------

        /// <summary>Host: validate and perform a door transition for this player.</summary>
        internal bool ServerTryUseDoor(int doorId, out string error)
        {
            error = null;
            var now = NetworkManager.ServerTime.Time;
            var door = Door.Get(doorId);

            if (door == null || door.Target == null) { error = "No such door."; return false; }
            if (door.AreaId != _area.CurrentArea) { error = "That door isn't here."; return false; }
            if (door.IsLockedOnServer) { error = "Locked."; return false; }
            if (TryGetComponent(out Gadgets.PlayerTraps traps) && Gadgets.Gadgets.BlocksActions(traps.ActiveEffect)) { error = "Not right now!"; return false; }
            if (Vector2.Distance(transform.position, door.Position) > Door.UseRange + 0.5f) { error = "Too far from the door."; return false; }
            if (now < _serverNextUse) { error = "Too soon."; return false; }

            _serverNextUse = now + useCooldown * 0.5f;
            var destination = door.Target;
            _area.ServerChangeArea(destination.AreaId);
            ArriveRpc(destination.ArrivalPoint);
            Debug.Log($"[Travel] Client {OwnerClientId} → {Area.NameOf(destination.AreaId)}");
            return true;
        }

        /// <summary>Host: move this player somewhere else entirely (e.g. back to their safehouse after a trap).</summary>
        internal void ServerTeleport(int areaId, Vector2 position)
        {
            if (_area.CurrentArea != areaId) _area.ServerChangeArea(areaId);
            ArriveRpc(position);
        }
    }
}
