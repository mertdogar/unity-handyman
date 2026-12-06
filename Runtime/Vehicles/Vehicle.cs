using System.Collections.Generic;
using UnityEngine;

namespace Handyman
{
    // A sim-cade vehicle on any collider: a raycast spring under each VehicleWheel below it, and tyre grip from its
    // own curve scaled by each wheel's load and the friction of the surface under it. Whoever sets Input drives it.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Vehicle : MonoBehaviour
    {
        // Unity's friction for a collider without a physics material.
        public const float DefaultGrip = 0.6f;

        [Tooltip("Spring stiffness as a bounce frequency in Hz, so it suits any mass.")]
        public float springFrequency = 1.8f;
        [Tooltip("Spring damping as a fraction of critical: 1 settles without bouncing.")]
        public float damping = 0.5f;
        [Tooltip("At full throttle from standstill, in m/s². Drive fades out towards Top Speed or Reverse Speed (m/s).")]
        public float acceleration = 7;
        public float topSpeed = 30, reverseSpeed = 8;
        [Tooltip("At full brake, and slowing a coasting vehicle, in m/s².")]
        public float braking = 14, rollingResistance = 0.3f;
        [Tooltip("Peak tyre grip as a multiple of the friction of the surface under the wheel.")]
        public float tyreGrip = 1.7f;
        [Tooltip("Sideways grip as a fraction of the peak, by slip angle in degrees.")]
        public AnimationCurve sideGrip = new(new Keyframe(0, 0, 0, 0.2f), new Keyframe(7, 1), new Keyframe(25, 0.8f), new Keyframe(90, 0.7f));
        [Tooltip("Sideways grip left on handbrake wheels while the handbrake is on, which also locks them.")]
        [Range(0, 1)] public float handbrakeGrip = 0.4f;
        [Tooltip("Degrees, and degrees per second.")]
        public float maxSteerAngle = 32, steerRate = 150;
        [Tooltip("Assist: the steering range left at top speed, as a fraction of Max Steer Angle.")]
        [Range(0, 1)] public float steerAtTopSpeed = 0.35f;
        [Tooltip("Assist: how strongly spin is damped while the vehicle slides sideways, per second.")]
        public float stability = 2;

        static readonly RaycastHit[] hits = new RaycastHit[8];
        Rigidbody body;
        VehicleWheel[] wheels;
        int driven;
        float steerAngle;

        public DriverInput Input { get; set; }
        public IReadOnlyList<VehicleWheel> Wheels => wheels;
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);
        // Degrees the steering wheels are turned, positive to the right.
        public float SteerAngle => steerAngle;

        public static float GripOf(Collider surface) => surface && surface.sharedMaterial ? surface.sharedMaterial.dynamicFriction : DefaultGrip;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            wheels = GetComponentsInChildren<VehicleWheel>();
            foreach (var w in wheels) if (w.drive) driven++;
        }

        void FixedUpdate()
        {
            if (wheels.Length == 0) return;
            float dt = Time.fixedDeltaTime, speed = ForwardSpeed;
            var input = Input;
            float steerLimit = maxSteerAngle * Mathf.Lerp(1, steerAtTopSpeed, Mathf.Abs(speed) / topSpeed);
            steerAngle = Mathf.MoveTowards(steerAngle, input.Steer * steerLimit, steerRate * dt);

            float limit = input.Throttle >= 0 ? topSpeed : reverseSpeed;
            float drive = input.Throttle * acceleration * body.mass * (1 - Mathf.Clamp01(Mathf.Sign(input.Throttle) * speed / limit)) / Mathf.Max(driven, 1);
            float share = body.mass / wheels.Length;
            foreach (var w in wheels) Simulate(w, input, dt, share, w.drive ? drive : 0);

            var up = transform.up;
            var planar = Vector3.ProjectOnPlane(body.linearVelocity, up);
            if (planar.sqrMagnitude > 1)
            {
                float sideways = Mathf.Abs(Vector3.Dot(planar.normalized, transform.right));
                body.AddTorque(-Vector3.Dot(body.angularVelocity, up) * stability * sideways * up, ForceMode.Acceleration);
            }
        }

        void Simulate(VehicleWheel w, DriverInput input, float dt, float share, float drive)
        {
            var t = w.transform;
            var up = transform.up;
            if (w.steer) t.localRotation = w.rest * Quaternion.Euler(0, steerAngle, 0);
            if (!Ground(t.position, -up, w.suspension + w.radius, out var hit))
            {
                w.Touch(null, 0, 0, w.suspension, 0, dt);
                return;
            }

            float length = hit.distance - w.radius;
            var velocity = body.GetPointVelocity(hit.point);
            float omega = 2 * Mathf.PI * springFrequency;
            float load = Mathf.Max(0, share * omega * (omega * (w.suspension - length) - 2 * damping * Vector3.Dot(velocity, up)));
            body.AddForceAtPosition(load * up, hit.point);

            var forward = Vector3.ProjectOnPlane(t.forward, hit.normal).normalized;
            var right = Vector3.Cross(hit.normal, forward);
            float along = Vector3.Dot(velocity, forward), across = Vector3.Dot(velocity, right);
            float grip = GripOf(hit.collider);
            float peak = grip * tyreGrip * load;
            bool locked = w.handbrake && input.Handbrake;

            float slip = Mathf.Atan2(Mathf.Abs(across), Mathf.Abs(along)) * Mathf.Rad2Deg;
            float side = -Mathf.Sign(across) * Mathf.Min(peak * sideGrip.Evaluate(slip) * (locked ? handbrakeGrip : 1), Mathf.Abs(across) * share / dt);
            float stop = locked ? peak : (input.Brake * braking + rollingResistance) * share;
            float push = (locked ? 0 : drive) - Mathf.Sign(along) * Mathf.Min(stop, Mathf.Abs(along) * share / dt);
            var force = Vector2.ClampMagnitude(new Vector2(push, side), peak);
            body.AddForceAtPosition(forward * force.x + right * force.y, hit.point);

            w.Touch(hit.collider, grip, load, length, along, dt);
        }

        bool Ground(Vector3 origin, Vector3 direction, float reach, out RaycastHit ground)
        {
            ground = default;
            int n = Physics.RaycastNonAlloc(origin, direction, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].rigidbody != body && (!ground.collider || hits[i].distance < ground.distance)) ground = hits[i];
            return ground.collider;
        }
    }
}
