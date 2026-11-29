using System.Collections.Generic;
using Spy.Core;
using Spy.Gadgets;
using Spy.Missions;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Appearance
{
    /// <summary>
    /// How a townsperson looks, spy or NPC alike: one of the shared looks (dealt by the host: players get the look
    /// fewest other players have, NPCs a random one), facing the way they move, with a simple code-driven bounce: a bob
    /// and squash when walking, a slow breath when idle, a rummaging jiggle while a spy searches or works. Facing is
    /// worked out from movement on every machine, so nothing extra is synced.
    ///
    /// Your own spy also gets a ring at its feet, drawn only on your screen, since everyone looks like a townsperson.
    /// </summary>
    public class CharacterAppearance : NetworkBehaviour
    {
        public static readonly List<CharacterAppearance> All = new();

        [SerializeField] CharacterLibrary library;
        [SerializeField] SpriteRenderer body;
        [SerializeField] SpriteRenderer ownRing;

        public readonly NetworkVariable<byte> LookIndex = new();

        public Facing Facing { get; private set; } = Facing.Front;
        public CharacterLibrary Library => library;
        public SpriteRenderer Body => body;

        Vector2 _lastPos;
        Vector2 _velocity;
        float _walkPhase;
        PlayerMission _mission;
        PlayerIdentity _identity;
        PlayerTraps _traps;
        Vector3 _bodyRest;

        void Awake()
        {
            _mission = GetComponent<PlayerMission>();
            _identity = GetComponent<PlayerIdentity>();
            _traps = GetComponent<PlayerTraps>();
            if (body != null) _bodyRest = body.transform.localPosition;
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsServer)
                LookIndex.Value = (byte)(NetworkObject.IsPlayerObject ? LeastUsedLook()
                    : Random.Range(0, library != null ? Mathf.Max(1, library.Count) : 1));
            LookIndex.OnValueChanged += OnLookChanged;
            _lastPos = transform.position;
            ApplySprite();

            if (ownRing != null)
            {
                ownRing.enabled = IsOwner && NetworkObject.IsPlayerObject;
                if (ownRing.sprite == null) ownRing.sprite = PlaceholderSprites.Ring;
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            LookIndex.OnValueChanged -= OnLookChanged;
        }

        /// <summary>Host: the look fewest other players have (NPCs don't count), ties broken at random.</summary>
        int LeastUsedLook()
        {
            int n = library != null ? Mathf.Max(1, library.Count) : 1;
            var counts = new int[n];
            foreach (var p in All)
                if (p != this && p.IsSpawned && p.NetworkObject.IsPlayerObject) counts[p.LookIndex.Value % n]++;
            int min = Mathf.Min(counts);
            var options = new List<int>();
            for (int i = 0; i < n; i++) if (counts[i] == min) options.Add(i);
            return options[Random.Range(0, options.Count)];
        }

        void OnLookChanged(byte _, byte __) => ApplySprite();

        void Update()
        {
            if (body == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector2 pos = transform.position;
            // Smoothed so interpolated remote movement and teleports don't flicker the view.
            var instant = (pos - _lastPos) / dt;
            _velocity = instant.magnitude > 20f ? Vector2.zero : Vector2.Lerp(_velocity, instant, 1f - Mathf.Exp(-dt * 12f));
            _lastPos = pos;

            var facing = CharacterFacing.From(_velocity, Facing);
            if (facing != Facing)
            {
                Facing = facing;
                ApplySprite();
            }
            Animate(dt);

            if (ownRing != null && ownRing.enabled && _identity != null)
            {
                var c = _identity.Color;
                ownRing.color = new Color(c.r, c.g, c.b, 0.9f);
            }
        }

        void Animate(float dt)
        {
            var t = body.transform;
            float speed = _velocity.magnitude;
            bool busy = _mission != null && _mission.PublicActivity.Value != Activity.None;

            float bob = 0f, squash = 0f, tilt = 0f;
            var effect = _traps != null ? _traps.ActiveEffect : TrapEffect.None;
            body.color = effect == TrapEffect.BlownUp ? new Color(0.35f, 0.33f, 0.32f) : Color.white;   // sooty
            if (effect != TrapEffect.None && TrapPose(effect, dt, t)) return;

            if (busy)
            {
                // Rummaging: quick side-to-side wobble with little hops.
                _walkPhase += dt * 14f;
                tilt = Mathf.Sin(_walkPhase) * 6f;
                bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f;
                squash = Mathf.Sin(_walkPhase * 2f) * 0.03f;
            }
            else if (speed > CharacterFacing.MinSpeed)
            {
                // Walking: two bounces per stride, a little lean into each step. Running (well above pedestrian pace)
                // bounces faster and higher with a bigger lean, so it's easy to spot.
                float run = Mathf.InverseLerp(3.6f, 5.5f, speed);
                _walkPhase += dt * Mathf.Lerp(Mathf.Lerp(8f, 11f, Mathf.InverseLerp(1f, 3.5f, speed)), 16f, run);
                bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * Mathf.Lerp(0.09f, 0.16f, run);
                squash = -Mathf.Cos(_walkPhase * 2f) * Mathf.Lerp(0.04f, 0.07f, run);
                tilt = Mathf.Sin(_walkPhase) * Mathf.Lerp(3.5f, 7f, run) * (Facing == Facing.Left ? -1f : 1f);
            }
            else
            {
                // Idle: a slow breath.
                _walkPhase += dt * 2.2f;
                squash = Mathf.Sin(_walkPhase) * 0.015f;
            }

            t.localPosition = _bodyRest + new Vector3(0, bob, 0);
            t.localScale = new Vector3(1f - squash * 0.6f, 1f + squash, 1f);
            t.localRotation = Quaternion.Euler(0, 0, tilt);
        }

        /// <summary>Slapstick poses for trap effects. Returns false to animate normally (e.g. slowed but walking).</summary>
        bool TrapPose(TrapEffect effect, float dt, Transform t)
        {
            float age = Time.time - _traps.EffectStartedAt;
            Vector3 offset = Vector3.zero, scale = Vector3.one;
            float tilt;
            switch (effect)
            {
                case TrapEffect.Tripped:
                case TrapEffect.Netted:
                    tilt = Facing == Facing.Left ? -90f : 90f;    // flat on your face
                    offset = new Vector3(0, 0.35f, 0);
                    break;
                case TrapEffect.Slipped:
                    tilt = age < Gadgets.Gadgets.SlideSeconds ? Mathf.Sin(age * 30f) * 25f : (Facing == Facing.Left ? 90f : -90f);
                    offset = new Vector3(0, age < Gadgets.Gadgets.SlideSeconds ? 0.05f : 0.35f, 0);
                    break;
                case TrapEffect.Punched:
                    tilt = age < 0.6f ? age * 1400f : 90f;          // spun round, then down
                    offset = new Vector3(0, age < 0.6f ? 0.3f : 0.35f, 0);
                    break;
                case TrapEffect.Squashed:
                    tilt = 0f;
                    scale = age < 0.3f ? Vector3.one : new Vector3(1.5f, 0.22f, 1f);   // flattened by the piano
                    break;
                case TrapEffect.BlownUp:
                    tilt = Mathf.Sin(age * 40f) * 4f;
                    offset = new Vector3(0, Mathf.Max(0, Mathf.Sin(Mathf.Min(age, 0.5f) * Mathf.PI * 2f) * 0.4f), 0);
                    break;
                case TrapEffect.Itchy:
                    _walkPhase += dt * 24f;                          // frantic scratching
                    tilt = Mathf.Sin(_walkPhase) * 12f;
                    offset = new Vector3(Mathf.Sin(_walkPhase * 0.5f) * 0.05f, Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f, 0);
                    break;
                case TrapEffect.Panicked:
                    _walkPhase += dt * 16f;                          // hopping about
                    tilt = Mathf.Sin(_walkPhase * 0.5f) * 10f;
                    offset = new Vector3(0, Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.35f, 0);
                    break;
                case TrapEffect.Smoking:
                    _walkPhase += dt * 20f;
                    tilt = Mathf.Sin(_walkPhase) * 5f;
                    return false;
                default:
                    return false;   // glued, oiled, stinky: walk as normal (slowly)
            }
            t.localPosition = _bodyRest + offset;
            t.localScale = scale;
            t.localRotation = Quaternion.Euler(0, 0, tilt);
            return true;
        }

        void ApplySprite()
        {
            if (body == null || library == null || library.Count == 0) return;
            var look = library.Get(LookIndex.Value);
            body.sprite = Facing switch
            {
                Facing.Back => look.back,
                Facing.Left or Facing.Right => look.side,
                _ => look.front,
            };
            body.flipX = Facing == Facing.Left;   // side views face right
        }

        /// <summary>Editor/builder setup.</summary>
        public void Configure(CharacterLibrary characterLibrary, SpriteRenderer bodyRenderer, SpriteRenderer ring)
        {
            library = characterLibrary;
            body = bodyRenderer;
            ownRing = ring;
        }
    }
}
