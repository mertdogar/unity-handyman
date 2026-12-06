using UnityEngine;

namespace Handyman
{
    // What a driver asks of a vehicle. Throttle below zero drives backwards; out-of-range values are clamped.
    public readonly struct DriverInput
    {
        public readonly float Throttle, Brake, Steer;
        public readonly bool Handbrake;

        public DriverInput(float throttle = 0, float brake = 0, float steer = 0, bool handbrake = false)
        {
            Throttle = Mathf.Clamp(throttle, -1, 1);
            Brake = Mathf.Clamp01(brake);
            Steer = Mathf.Clamp(steer, -1, 1);
            Handbrake = handbrake;
        }
    }
}
