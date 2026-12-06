using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples.RaceTrack
{
    // A minimal character for walking to the car: WASD or arrows, relative to the camera.
    [RequireComponent(typeof(CharacterController))]
    public sealed class SampleWalker : MonoBehaviour
    {
        public Transform view;
        public float speed = 4, turnSpeed = 12, gravity = -20;

        CharacterController body;
        float fall;

        void Awake() => body = GetComponent<CharacterController>();

        void Update()
        {
            var k = Keyboard.current;
            Vector2 input = Vector2.zero;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) input.y += 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) input.y -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) input.x += 1;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) input.x -= 1;
            }
            Vector3 forward = view ? Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 move = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1) * speed;
            if (move.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), turnSpeed * Time.deltaTime);
            fall = body.isGrounded ? -1 : fall + gravity * Time.deltaTime;
            body.Move((move + Vector3.up * fall) * Time.deltaTime);
        }
    }
}
