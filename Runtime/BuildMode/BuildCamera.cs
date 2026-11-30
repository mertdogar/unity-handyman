using UnityEngine;

namespace Handyman
{
    // Optional orbit camera for Build mode. BuildModeController enables it on entering Build mode, drives it
    // each frame and disables it on leaving, so your own camera script can take over again.
    [RequireComponent(typeof(Camera))]
    public sealed class BuildCamera : MonoBehaviour
    {
        public Vector3 focus;
        public float yaw = 30, pitch = 55, distance = 16;
        public float minDistance = 3, maxDistance = 80, minPitch = 10, maxPitch = 89;
        public float orbitDegreesPerPixel = 0.25f, keyDegreesPerSecond = 90;

        public Camera Camera => GetComponent<Camera>();
        public Vector3 Forward => Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        public Vector3 Right => Quaternion.Euler(0, yaw, 0) * Vector3.right;

        internal void Tick(BuildInput input, bool pointerFree, bool panWithArrows, float dt)
        {
            Vector2 delta = input.Vector("PointerDelta");
            bool command = input.Held("Command");
            if (pointerFree && (input.Held("Orbit") || (input.Held("Alt") && input.Held("Click"))))
            {
                yaw += delta.x * orbitDegreesPerPixel;
                pitch = Mathf.Clamp(pitch - delta.y * orbitDegreesPerPixel, minPitch, maxPitch);
            }
            yaw += input.Axis("Rotate") * keyDegreesPerSecond * dt;

            Vector2 move = command ? Vector2.zero : input.Vector("Move");
            if (panWithArrows)
                move += new Vector2((input.Held("NudgeRight") ? 1 : 0) - (input.Held("NudgeLeft") ? 1 : 0), (input.Held("NudgeUp") ? 1 : 0) - (input.Held("NudgeDown") ? 1 : 0));
            focus += (Right * move.x + Forward * move.y) * distance * 0.8f * dt;
            if (pointerFree && input.Held("Pan")) focus -= (Right * delta.x + Forward * delta.y) * distance * 0.0015f;

            if (pointerFree)
            {
                // Mouse wheels report about 120 per notch; trackpads report small continuous values.
                Vector2 scroll = input.Vector("Scroll");
                Vector2 steps = new(Mathf.Clamp(scroll.x / 120f, -1, 1), Mathf.Clamp(scroll.y / 120f, -1, 1));
                if (input.Held("Fine")) focus += (Right * steps.x - Forward * steps.y) * distance * 0.1f;
                else distance *= 1 - steps.y * 0.15f;
            }
            distance = Mathf.Clamp(distance * (1 - input.Axis("Zoom") * dt), minDistance, maxDistance);
            Apply();
        }

        public void Apply()
        {
            transform.position = focus + Quaternion.Euler(pitch, yaw, 0) * new Vector3(0, 0, -distance);
            transform.LookAt(focus);
        }
    }
}
