using UnityEngine;

namespace Spy.Core
{
    /// <summary>Smoothly follows the local player, kept inside the current area's bounds.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] float smoothTime = 0.12f;

        public Transform Target { get; set; }

        /// <summary>World rectangle the view must stay inside (null = unbounded).</summary>
        public Rect? Bounds { get; set; }

        Camera _cam;
        Vector3 _velocity;

        void Awake() => _cam = GetComponent<Camera>();

        void LateUpdate()
        {
            if (Target == null) return;
            var goal = Clamp(Target.position);
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref _velocity, smoothTime);
        }

        public void SnapToTarget()
        {
            if (Target == null) return;
            transform.position = Clamp(Target.position);
            _velocity = Vector3.zero;
        }

        Vector3 Clamp(Vector3 p)
        {
            var z = transform.position.z;
            if (Bounds is not { } b || _cam == null) return new Vector3(p.x, p.y, z);

            float halfH = _cam.orthographicSize;
            float halfW = halfH * _cam.aspect;

            // If the area is smaller than the view, centre on it.
            float x = b.width <= halfW * 2 ? b.center.x : Mathf.Clamp(p.x, b.xMin + halfW, b.xMax - halfW);
            float y = b.height <= halfH * 2 ? b.center.y : Mathf.Clamp(p.y, b.yMin + halfH, b.yMax - halfH);
            return new Vector3(x, y, z);
        }
    }
}
