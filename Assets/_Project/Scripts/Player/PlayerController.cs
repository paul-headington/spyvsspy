using Spy.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spy.Player
{
    /// <summary>
    /// Top-down movement for the owning client. Position is synced by an
    /// owner-authoritative NetworkTransform; other players see interpolated movement.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : NetworkBehaviour
    {
        [SerializeField] float moveSpeed = 4.5f;

        public float MoveSpeed => moveSpeed;

        Rigidbody2D _rb;
        InputAction _move;
        Vector2 _input;

        void Awake() => _rb = GetComponent<Rigidbody2D>();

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
        }

        void Update()
        {
            if (!IsOwner || _move == null) return;
            // Ignore keys while typing in a text field.
            _input = Application.isFocused ? Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        }

        void FixedUpdate()
        {
            if (!IsOwner || !IsSpawned) return;
            _rb.linearVelocity = _input * moveSpeed;
        }
    }
}
