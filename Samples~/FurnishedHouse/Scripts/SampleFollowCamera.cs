using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples
{
    // Follows the walker from behind and above; right-drag turns it.
    public sealed class SampleFollowCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 6, height = 3.5f, yaw;

        void LateUpdate()
        {
            if (!target) return;
            var m = Mouse.current;
            if (m != null && m.rightButton.isPressed) yaw += m.delta.ReadValue().x * 0.25f;
            Vector3 focus = target.position + Vector3.up * 1.2f;
            transform.position = focus + Quaternion.Euler(0, yaw, 0) * new Vector3(0, height, -distance);
            transform.LookAt(focus);
        }
    }
}
