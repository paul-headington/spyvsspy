using Spy.Core;
using Spy.Gadgets;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spy.Player
{
    /// <summary>
    /// Top-down movement for the owning client. Position is synced by an owner-authoritative NetworkTransform; other
    /// players see interpolated movement.
    ///
    /// Spies walk at pedestrian pace (NPCs walk 2.4–3.4 tiles/s), so walking normally blends in. Holding Run
    /// (Shift, or the left trigger / left stick click on a gamepad) is much faster, and much easier to spot.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : NetworkBehaviour
    {
        [SerializeField] float walkSpeed = 3f;
        [SerializeField] float runSpeed = 5.5f;

        public float WalkSpeed => walkSpeed;
        public float RunSpeed => runSpeed;
        /// <summary>Owner: whether Run is held while moving.</summary>
        public bool IsRunning { get; private set; }

        Rigidbody2D _rb;
        PlayerTraps _traps;
        InputAction _move, _run;
        Vector2 _input;
        bool _driven;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _traps = GetComponent<PlayerTraps>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;

            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");
            _move.Enable();

            _run = new InputAction("Run", InputActionType.Button);
            _run.AddBinding("<Keyboard>/leftShift");
            _run.AddBinding("<Keyboard>/rightShift");
            _run.AddBinding("<Gamepad>/leftTrigger");
            _run.AddBinding("<Gamepad>/leftStickPress");
            _run.Enable();

            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow follow))
            {
                follow.Target = transform;
                follow.SnapToTarget();
            }
        }

        public override void OnNetworkDespawn()
        {
            _move?.Disable();
            _move?.Dispose();
            _move = null;
            _run?.Disable();
            _run?.Dispose();
            _run = null;
        }

        /// <summary>Movement speed for a stick deflection (0–1) with or without Run held.</summary>
        public float SpeedFor(float deflection, bool running) => deflection * (running ? runSpeed : walkSpeed);

        /// <summary>Owner: drive movement directly instead of reading input (tests, and later bots or touch controls).</summary>
        public void Drive(Vector2 move, bool run)
        {
            _driven = true;
            _input = Vector2.ClampMagnitude(move, 1f);
            IsRunning = run && _input.sqrMagnitude > 0.01f;
        }

        public void StopDriving() => _driven = false;

        void Update()
        {
            if (!IsOwner || _move == null || _driven) return;
            // Ignore keys while typing in a text field.
            bool focused = Application.isFocused;
            // While a mini-game is open the movement keys play it instead.
            if (Spy.MiniGames.MiniGameRunner.Active) focused = false;
            _input = focused ? Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            IsRunning = focused && _run.IsPressed() && _input.sqrMagnitude > 0.01f;
        }

        void FixedUpdate()
        {
            if (!IsOwner || !IsSpawned) return;
            var effect = _traps != null ? _traps.ActiveEffect : TrapEffect.None;
            bool running = IsRunning && !Gadgets.Gadgets.BlocksRunning(effect);
            var wanted = _input.normalized * SpeedFor(_input.magnitude, running) * Gadgets.Gadgets.SpeedMultiplier(effect);

            switch (effect)
            {
                case TrapEffect.Slipped:
                    // Skid along the way you were going, then sit there dazed.
                    bool skidding = Time.time - _traps.EffectStartedAt < Gadgets.Gadgets.SlideSeconds;
                    _rb.linearVelocity = skidding ? _traps.SlideDirection * Gadgets.Gadgets.SlideSpeed : Vector2.zero;
                    return;
                case TrapEffect.Oiled:
                    // Like ice: you only slowly change direction and keep sliding when you let go.
                    _rb.linearVelocity = Vector2.Lerp(_rb.linearVelocity, wanted, Time.fixedDeltaTime * 1.5f);
                    return;
                case TrapEffect.Panicked:
                    // Hopping about: your steps go every which way.
                    float t = Time.time * 9f;
                    _rb.linearVelocity = wanted + new Vector2(Mathf.Sin(t * 1.3f), Mathf.Cos(t)) * 1.6f;
                    return;
                default:
                    _rb.linearVelocity = wanted;
                    return;
            }
        }
    }
}
