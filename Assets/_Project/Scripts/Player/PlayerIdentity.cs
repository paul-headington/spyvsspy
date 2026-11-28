using System.Collections.Generic;
using Spy.Core;
using Spy.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Player
{
    /// <summary>
    /// Synced name and colour. The host owns both values: clients request a name,
    /// the host sanitises it and assigns a colour no one else is using.
    /// </summary>
    public class PlayerIdentity : NetworkBehaviour
    {
        public static readonly List<PlayerIdentity> All = new();

        public readonly NetworkVariable<FixedString32Bytes> DisplayName = new();
        public readonly NetworkVariable<byte> ColorIndex = new();

        [SerializeField] SpriteRenderer body;

        public Color Color => PlayerPalette.Get(ColorIndex.Value);

        void Awake()
        {
            if (body != null) body.sprite = PlaceholderSprites.Circle;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            ColorIndex.OnValueChanged += OnColorChanged;
            ApplyColor();

            if (IsServer) ColorIndex.Value = (byte)FirstFreeColor();
            if (IsOwner) SubmitNameServerRpc(LocalProfile.Name);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            ColorIndex.OnValueChanged -= OnColorChanged;
        }

        [Rpc(SendTo.Server)]
        void SubmitNameServerRpc(string requested, RpcParams rpcParams = default)
        {
            // Only the owner may name itself.
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;

            var name = LocalProfile.Sanitize(requested);
            if (string.IsNullOrEmpty(name)) name = $"Agent{OwnerClientId}";
            DisplayName.Value = new FixedString32Bytes(name);
        }

        int FirstFreeColor()
        {
            var used = new HashSet<int>();
            foreach (var p in All)
                if (p != this && p.IsSpawned) used.Add(p.ColorIndex.Value);
            for (int i = 0; i < PlayerPalette.Count; i++)
                if (!used.Contains(i)) return i;
            return (int)(OwnerClientId % (ulong)PlayerPalette.Count);
        }

        void OnColorChanged(byte _, byte __) => ApplyColor();

        void ApplyColor()
        {
            if (body != null) body.color = Color;
        }

        /// <summary>During a blackout you only make out people within your own pool of light.</summary>
        public static bool InTheDark(Vector3 position)
        {
            if (!WorldState.HasLocal(WorldFlags.Blackout)) return false;
            var local = PlayerTravel.Local;
            return local == null || Vector2.Distance(local.transform.position, position) > 3.5f;
        }

        // Prototype name label; replaced by world-space UI in the art pass.
        void OnGUI()
        {
            var cam = Camera.main;
            if (!IsSpawned || cam == null) return;
            if (TryGetComponent(out Spy.Networking.AreaMember area) && !area.IsVisibleLocally) return;
            if (!IsOwner && InTheDark(transform.position)) return;

            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 0.75f);
            if (screen.z < 0) return;

            var s = DebugGui.ScaleFactor;
            DebugGui.Scale();
            var label = DisplayName.Value.ToString();
            var size = GUI.skin.label.CalcSize(new GUIContent(label));
            var rect = new Rect(screen.x / s - size.x / 2, (Screen.height - screen.y) / s - size.y, size.x, size.y);
            GUI.Label(rect, IsOwner ? $"<b>{label}</b>" : label, DebugGui.Rich);
        }
    }
}
