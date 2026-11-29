using System.Collections.Generic;
using Spy.Missions;
using Spy.Networking;
using Spy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spy.Gadgets
{
    /// <summary>
    /// A spy's gadgets and traps, on their player object.
    ///
    /// Public to everyone in the area: the trap effect you're under (<see cref="Effect"/>), so everyone nearby sees you
    /// fall flat, skid, scratch or get squashed. Private to the owner (sent by the host): the gadget you carry, where your
    /// own traps are, and any traps you've spotted with the magnifying glass or the defusing kit. Nobody else's client
    /// ever learns where a trap is.
    ///
    /// The owner presses Gadget [G] to set the gadget they carry (or use it, for the magnifying glass).
    /// </summary>
    public class PlayerTraps : NetworkBehaviour
    {
        public static PlayerTraps Local { get; private set; }

        /// <summary>The trap effect you're under (public).</summary>
        public readonly NetworkVariable<TrapEffect> Effect = new();
        /// <summary>Server time the effect ends.</summary>
        public readonly NetworkVariable<double> EffectEndsAt = new();

        public struct KnownTrap
        {
            public int id;
            public GadgetKind kind;
            public int area;
            public Vector2 position;
            public bool mine;
        }

        // ---------- What the owner knows ----------

        public GadgetKind Gadget { get; private set; }
        public IReadOnlyList<KnownTrap> MyTraps => _mine;
        public IReadOnlyList<KnownTrap> Spotted => _spotted;
        public double SpottedUntil { get; private set; }

        /// <summary>The effect right now (none once its time is up, even before the host clears it).</summary>
        public TrapEffect ActiveEffect =>
            IsSpawned && Effect.Value != TrapEffect.None && (NetworkManager.ServerTime.Time < EffectEndsAt.Value || Gadgets.IsDeath(Effect.Value))
                ? Effect.Value : TrapEffect.None;

        /// <summary>Owner: when the current effect began (local time) and which way you were going (for skids).</summary>
        public float EffectStartedAt { get; private set; }
        public Vector2 SlideDirection { get; private set; } = Vector2.right;

        readonly List<KnownTrap> _mine = new();
        readonly List<KnownTrap> _spotted = new();
        InputAction _use;
        Rigidbody2D _rb;
        Vector2 _lastMove = Vector2.down;

        // Visuals
        SpriteRenderer _overlay;
        readonly List<SpriteRenderer> _mice = new();

        void Awake() => _rb = GetComponent<Rigidbody2D>();

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            Local = this;
            _use = new InputAction("Gadget", InputActionType.Button);
            _use.AddBinding("<Keyboard>/g");
            _use.AddBinding("<Gamepad>/buttonWest");
            _use.performed += _ => UseGadget();
            _use.Enable();
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
            _use?.Disable();
            _use?.Dispose();
            _use = null;
        }

        TrapEffect _seen;

        /// <summary>Notices a new effect (checked every frame and physics step, so it works the same on host and clients).</summary>
        void NoticeEffect()
        {
            if (!IsSpawned || Effect.Value == _seen) return;
            _seen = Effect.Value;
            EffectStartedAt = Time.time;
            if (_seen == TrapEffect.Slipped) SlideDirection = _lastMove;
        }

        void Update() => NoticeEffect();

        void FixedUpdate()
        {
            NoticeEffect();
            if (IsOwner && _rb != null && _rb.linearVelocity.sqrMagnitude > 0.5f && ActiveEffect == TrapEffect.None)
                _lastMove = _rb.linearVelocity.normalized;
        }

        // ---------- Owner requests ----------

        /// <summary>Owner: set (or use) the gadget you carry.</summary>
        public void UseGadget()
        {
            if (!IsOwner || !Application.isFocused) return;
            var mission = GetComponent<PlayerMission>();
            if (Gadget == GadgetKind.None || (mission != null && mission.IsBusy)) return;
            UseGadgetRpc();
        }

        public void RequestDisarm(int trapId)
        {
            if (IsOwner) DisarmRpc(trapId);
        }

        public void RequestPickUpBag(int bagId)
        {
            if (IsOwner) PickUpBagRpc(bagId);
        }

        /// <summary>Owner: struggle against the net (each press gets you out a little sooner).</summary>
        public void Struggle()
        {
            if (IsOwner && ActiveEffect == TrapEffect.Netted) StruggleRpc();
        }

        [Rpc(SendTo.Server)]
        void UseGadgetRpc(RpcParams p = default)
        {
            if (!FromOwner(p, out var mission)) return;
            if (!MatchManager.Instance.ServerTryUseGadget(mission, out var error)) mission.MessageRpc(error);
        }

        [Rpc(SendTo.Server)]
        void DisarmRpc(int trapId, RpcParams p = default)
        {
            if (!FromOwner(p, out var mission)) return;
            if (!MatchManager.Instance.ServerTryDisarm(mission, trapId, out var error)) mission.MessageRpc(error);
        }

        [Rpc(SendTo.Server)]
        void PickUpBagRpc(int bagId, RpcParams p = default)
        {
            if (!FromOwner(p, out var mission)) return;
            if (!MatchManager.Instance.ServerTryPickUpBag(mission, bagId, out var error)) mission.MessageRpc(error);
        }

        [Rpc(SendTo.Server)]
        void StruggleRpc(RpcParams p = default)
        {
            if (FromOwner(p, out var mission)) MatchManager.Instance.ServerStruggle(mission);
        }

        bool FromOwner(RpcParams p, out PlayerMission mission)
        {
            mission = GetComponent<PlayerMission>();
            return p.Receive.SenderClientId == OwnerClientId && mission != null && MatchManager.Instance != null;
        }

        // ---------- Host → owner ----------

        [Rpc(SendTo.Owner)]
        internal void GadgetRpc(GadgetKind kind) => Gadget = kind;

        [Rpc(SendTo.Owner)]
        internal void MyTrapsRpc(int[] ids, byte[] kinds, int[] areas, Vector2[] positions)
        {
            Fill(_mine, ids, kinds, areas, positions, mine: true);
        }

        [Rpc(SendTo.Owner)]
        internal void SpottedRpc(int[] ids, byte[] kinds, int[] areas, Vector2[] positions, double until)
        {
            Fill(_spotted, ids, kinds, areas, positions, mine: false);
            SpottedUntil = until;
        }

        static void Fill(List<KnownTrap> list, int[] ids, byte[] kinds, int[] areas, Vector2[] positions, bool mine)
        {
            list.Clear();
            for (int i = 0; ids != null && i < ids.Length; i++)
                list.Add(new KnownTrap { id = ids[i], kind = (GadgetKind)kinds[i], area = areas[i], position = positions[i], mine = mine });
        }

        /// <summary>Owner: the traps you can see right now (yours, and any you've spotted that are still showing).</summary>
        public IEnumerable<KnownTrap> VisibleTraps()
        {
            foreach (var t in _mine) yield return t;
            if (NetworkManager != null && NetworkManager.ServerTime.Time < SpottedUntil)
                foreach (var t in _spotted) yield return t;
        }

        /// <summary>Host/tests: forget everything (new match).</summary>
        internal void ResetOwnerView()
        {
            Gadget = GadgetKind.None;
            _mine.Clear();
            _spotted.Clear();
            SpottedUntil = 0;
        }

        [Rpc(SendTo.Owner)]
        internal void ResetRpc() => ResetOwnerView();

        // ---------- Visuals (every machine) ----------

        void LateUpdate()
        {
            var e = ActiveEffect;
            bool visible = !TryGetComponent(out AreaMember area) || area.IsVisibleLocally;
            UpdateOverlay(visible ? e : TrapEffect.None);
        }

        void UpdateOverlay(TrapEffect e)
        {
            string fx = e switch
            {
                TrapEffect.Netted => "fx-net",
                TrapEffect.Stinky => "fx-stink-cloud",
                TrapEffect.Tripped or TrapEffect.Slipped => "fx-dazed-stars",
                TrapEffect.Punched => "fx-boxing-glove",
                TrapEffect.BlownUp => "fx-poof",
                TrapEffect.Squashed => "fx-piano",
                TrapEffect.Glued => "fx-glue",
                TrapEffect.Oiled => "fx-glue",
                _ => null,
            };
            var sprite = Gadgets.Sprite(fx);
            if (sprite == null)
            {
                if (_overlay != null) _overlay.enabled = false;
            }
            else
            {
                if (_overlay == null) _overlay = MakeRenderer("TrapOverlay");
                _overlay.enabled = true;
                _overlay.sprite = sprite;
                float age = Time.time - EffectStartedAt;
                var t = _overlay.transform;
                t.localRotation = Quaternion.identity;
                _overlay.color = Color.white;
                _overlay.sortingOrder = 2;
                switch (e)
                {
                    case TrapEffect.Netted:
                        t.localPosition = new Vector3(0, 0.1f, 0); t.localScale = Vector3.one * 1.3f; break;
                    case TrapEffect.Stinky:
                        t.localPosition = new Vector3(Mathf.Sin(Time.time * 2f) * 0.15f, 0.6f, 0);
                        t.localScale = Vector3.one * (1.4f + Mathf.Sin(Time.time * 3f) * 0.08f);
                        _overlay.color = new Color(1, 1, 1, 0.8f); break;
                    case TrapEffect.Tripped:
                    case TrapEffect.Slipped:
                        t.localPosition = new Vector3(0, 0.55f, 0); t.localScale = new Vector3(0.9f, 0.45f, 1f); break;
                    case TrapEffect.Punched:
                        t.localPosition = new Vector3(-1.1f + Mathf.Min(age * 6f, 0.6f), 0.4f, 0); t.localScale = Vector3.one * 0.9f; break;
                    case TrapEffect.BlownUp:
                        t.localPosition = new Vector3(0, 0.5f, 0); t.localScale = Vector3.one * (1.2f + Mathf.Min(age, 0.4f));
                        _overlay.color = new Color(1, 1, 1, Mathf.Clamp01(1.6f - age)); break;
                    case TrapEffect.Squashed:
                        // Falls from above, lands on them.
                        t.localPosition = new Vector3(0, Mathf.Max(0.5f, 6f - age * 18f), 0); t.localScale = Vector3.one * 1.4f; break;
                    case TrapEffect.Glued:
                        t.localPosition = new Vector3(0, -0.45f, 0); t.localScale = new Vector3(1.3f, 0.5f, 1f); _overlay.sortingOrder = -3; break;
                    case TrapEffect.Oiled:
                        t.localPosition = new Vector3(0, -0.45f, 0); t.localScale = new Vector3(1.3f, 0.5f, 1f); _overlay.sortingOrder = -3;
                        _overlay.color = new Color(0.25f, 0.2f, 0.15f, 0.85f); break;
                }
            }

            // A little swarm of mice circling your feet.
            bool mice = e == TrapEffect.Panicked && Gadgets.Sprite("fx-mouse") != null;
            while (mice && _mice.Count < 3) _mice.Add(MakeRenderer("Mouse"));
            for (int i = 0; i < _mice.Count; i++)
            {
                _mice[i].enabled = mice;
                if (!mice) continue;
                _mice[i].sprite = Gadgets.Sprite("fx-mouse");
                float a = Time.time * 5f + i * 2.1f;
                _mice[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 0.6f, -0.35f + Mathf.Sin(a) * 0.2f, 0);
                _mice[i].transform.localScale = Vector3.one * 0.35f;
                _mice[i].flipX = Mathf.Sin(a) > 0;
                _mice[i].sortingOrder = 1;
            }
        }

        SpriteRenderer MakeRenderer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.spriteSortPoint = SpriteSortPoint.Pivot;
            return r;
        }

        void OnGUI()
        {
            var cam = Camera.main;
            if (!IsSpawned || cam == null) return;
            DebugGui.Scale();
            float s = DebugGui.ScaleFactor;

            // The public tell over a trapped spy's head.
            var e = ActiveEffect;
            bool visible = !TryGetComponent(out AreaMember area) || area.IsVisibleLocally;
            if (e != TrapEffect.None && visible && (IsOwner || !Spy.Player.PlayerIdentity.InTheDark(transform.position)))
            {
                var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.1f);
                if (screen.z > 0)
                    GUI.Label(new Rect(screen.x / s - 80, (Screen.height - screen.y) / s - 20, 160, 20),
                        $"<b><color=#ff8a65>{Gadgets.Tell(e)}</color></b>", Centre);
            }

            // Your own traps, and any you've spotted, drawn where they are (only on your screen).
            if (!IsOwner || !TryGetComponent(out AreaMember me)) return;
            foreach (var t in VisibleTraps())
            {
                if (t.area != me.CurrentArea) continue;
                var p = cam.WorldToScreenPoint(t.position);
                if (p.z < 0) continue;
                var icon = Gadgets.Icon(t.kind);
                var r = new Rect(p.x / s - 14, (Screen.height - p.y) / s - 14, 28, 28);
                var old = GUI.color;
                GUI.color = t.mine ? new Color(1, 1, 1, 0.55f) : new Color(1f, 0.45f, 0.4f, 0.95f);
                if (icon != null) GUI.DrawTexture(r, icon.texture, ScaleMode.ScaleToFit);
                else GUI.Box(r, "!");
                GUI.color = old;
                if (!t.mine) GUI.Label(new Rect(r.x - 40, r.yMax, 108, 18), "<size=10><color=#ff8a80>trap!</color></size>", Centre);
            }
        }

        static GUIStyle _centre;
        static GUIStyle Centre => _centre ??= new GUIStyle(DebugGui.Rich) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
    }
}
