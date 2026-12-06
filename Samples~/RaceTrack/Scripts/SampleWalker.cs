using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Samples.RaceTrack
{
    // A minimal character for walking to the kart: WASD or arrows, relative to the camera. Its feet keep to the ground
    // under them while it walks. It sits in the kart's seat while driving, with its hands on the steering wheel and its
    // feet on the pedals when the vehicle has them.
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
        [Tooltip("Hip, knee and ankle.")]
        public Transform[] leftLeg = new Transform[3], rightLeg = new Transform[3];
        [Tooltip("Lowered so the lower foot reaches the ground.")]
        public Transform hips;
        [Tooltip("How far above and below the character's floor the feet look for ground, in metres.")]
        public float stepUp = 0.3f, stepDown = 0.3f;

        CharacterController body;
        SampleKartControls controls;
        bool seated;
        float fall, hipsDrop;

        void Awake() => body = GetComponent<CharacterController>();

        void OnDisable()
        {
            if (model) model.CrossFade(idle, 0.2f);
        }

        public void Sit(Transform seat)
        {
            seated = true;
            controls = seat.GetComponentInParent<SampleKartControls>();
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
            controls = null;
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
            if (controls)
            {
                Reach(leftArm, controls.leftGrip.position, -transform.right - transform.up);
                Reach(rightArm, controls.rightGrip.position, transform.right - transform.up);
                Reach(leftLeg, controls.leftFoot.position, transform.up - transform.right * 0.3f);
                Reach(rightLeg, controls.rightFoot.position, transform.up + transform.right * 0.3f);
            }
            else if (!seated) Plant();
        }

        // Raises or lowers each animated foot by the ground under it, and drops the hips so the lower one can reach.
        void Plant()
        {
            float left = Ground(leftLeg[2].position), right = Ground(rightLeg[2].position);
            Vector3 leftFoot = leftLeg[2].position + Vector3.up * left, rightFoot = rightLeg[2].position + Vector3.up * right;
            hipsDrop = Mathf.Lerp(hipsDrop, Mathf.Min(0, left, right), 1 - Mathf.Exp(-12 * Time.deltaTime));
            hips.position += Vector3.up * hipsDrop;
            Reach(leftLeg, leftFoot, transform.forward);
            Reach(rightLeg, rightFoot, transform.forward);
        }

        // The height of the ground under a point, relative to the character's floor.
        float Ground(Vector3 point)
        {
            float floor = transform.position.y;
            var from = new Vector3(point.x, floor + stepUp, point.z);
            return Physics.Raycast(from, Vector3.down, out var hit, stepUp + stepDown, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point.y - floor
                : 0;
        }

        // Bends a limb so its end reaches the target, the middle joint turned the given way.
        static void Reach(Transform[] limb, Vector3 target, Vector3 bend) =>
            SampleTwoBoneIK.Solve(limb[0], limb[1], limb[2], target, limb[0].position + bend * 0.5f);
    }
}
