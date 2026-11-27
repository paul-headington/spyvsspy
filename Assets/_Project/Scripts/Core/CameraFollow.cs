using UnityEngine;

namespace Spy.Core
{
    /// <summary>Smoothly follows the local player.</summary>
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] float smoothTime = 0.12f;

        public Transform Target { get; set; }
        Vector3 _velocity;

        void LateUpdate()
        {
            if (Target == null) return;
            var goal = new Vector3(Target.position.x, Target.position.y, transform.position.z);
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref _velocity, smoothTime);
        }

        public void SnapToTarget()
        {
            if (Target == null) return;
            transform.position = new Vector3(Target.position.x, Target.position.y, transform.position.z);
            _velocity = Vector3.zero;
        }
    }
}
