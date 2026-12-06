using UnityEngine;

namespace Handyman
{
    // One wheel of the Vehicle above it. Its position is the top of the suspension; the tyre hangs below it.
    public sealed class VehicleWheel : MonoBehaviour
    {
        public float radius = 0.35f;
        [Tooltip("How far the wheel's centre hangs below this transform with the spring fully extended, in metres.")]
        public float suspension = 0.3f;
        public bool steer, drive, handbrake;
        [Tooltip("Optional. Moved along the suspension, steered and spun about its local X axis.")]
        public Transform model;

        public bool Grounded { get; private set; }
        public Collider Surface { get; private set; }
        public float Grip { get; private set; }
        public float Load { get; private set; }

        internal Quaternion rest;
        Quaternion modelRest;
        float spin;

        void Awake()
        {
            rest = transform.localRotation;
            if (model) modelRest = Quaternion.Inverse(transform.rotation) * model.rotation;
        }

        internal void Touch(Collider surface, float grip, float load, float length, float rolling, float dt)
        {
            Grounded = surface;
            Surface = surface;
            Grip = grip;
            Load = load;
            if (!model) return;
            spin = (spin + rolling / radius * dt * Mathf.Rad2Deg) % 360;
            model.SetPositionAndRotation(transform.position - transform.up * length, transform.rotation * Quaternion.Euler(spin, 0, 0) * modelRest);
        }
    }
}
