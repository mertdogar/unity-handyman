using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples.RaceTrack
{
    // Follows its target from behind and above; right-drag turns it. With chase on, it swings round behind the
    // target's heading and follows closer.
    public sealed class SampleFollowCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 7, height = 3, yaw;
        public float chaseDistance = 4, chaseHeight = 1;
        public bool chase;
        public float chaseRate = 3;

        void LateUpdate()
        {
            if (!target) return;
            var m = Mouse.current;
            if (m != null && m.rightButton.isPressed) yaw += m.delta.ReadValue().x * 0.25f;
            else if (chase) yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, chaseRate * Time.deltaTime);
            Vector3 focus = target.position + Vector3.up * 1.2f;
            transform.position = focus + Quaternion.Euler(0, yaw, 0) * (chase ? new Vector3(0, chaseHeight, -chaseDistance) : new Vector3(0, height, -distance));
            transform.LookAt(focus);
        }
    }
}
