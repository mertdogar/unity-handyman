using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples.RaceTrack
{
    // A minimal character for walking to the kart: WASD or arrows, relative to the camera. It sits in the kart's seat
    // while driving, with its hands on the steering wheel when the vehicle has one.
    [RequireComponent(typeof(CharacterController))]
    public sealed class SampleWalker : MonoBehaviour
    {
        public Transform view;
        public float speed = 4, turnSpeed = 12, gravity = -20;
        [Tooltip("Plays the clips below by name.")]
        public Animation model;
        public string idle = "Idle", walk = "Running_A", sit = "Sit_Floor_Idle";
        [Tooltip("Where the character stands relative to the seat it sits in.")]
        public Vector3 sitOffset;
        [Tooltip("Shoulder, elbow and wrist.")]
        public Transform[] leftArm = new Transform[3], rightArm = new Transform[3];

        CharacterController body;
        SampleSteeringWheel steering;
        bool seated;
        float fall;

        void Awake() => body = GetComponent<CharacterController>();

        void OnDisable()
        {
            if (model) model.CrossFade(idle, 0.2f);
        }

        public void Sit(Transform seat)
        {
            seated = true;
            steering = seat.GetComponentInParent<SampleSteeringWheel>();
            body.enabled = false;
            transform.SetParent(seat, false);
            transform.SetLocalPositionAndRotation(sitOffset, Quaternion.identity);
            if (model) model.CrossFade(sit, 0.2f);
        }

        public void Stand(Vector3 at)
        {
            transform.SetParent(null);
            transform.SetPositionAndRotation(at, Quaternion.Euler(0, transform.eulerAngles.y, 0));
            body.enabled = true;
            seated = false;
            steering = null;
        }

        void Update()
        {
            if (seated) return;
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
            bool moving = move.sqrMagnitude > 0.01f;
            if (moving)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), turnSpeed * Time.deltaTime);
            if (model) model.CrossFade(moving ? walk : idle, 0.2f);
            fall = body.isGrounded ? -1 : fall + gravity * Time.deltaTime;
            body.Move((move + Vector3.up * fall) * Time.deltaTime);
        }

        void LateUpdate()
        {
            if (!steering) return;
            Grip(leftArm, steering.leftGrip, -1);
            Grip(rightArm, steering.rightGrip, 1);
        }

        void Grip(Transform[] arm, Transform grip, float side)
        {
            Vector3 elbow = arm[0].position + (transform.right * side - transform.up) * 0.5f;
            SampleTwoBoneIK.Solve(arm[0], arm[1], arm[2], grip.position, elbow);
        }
    }
}
