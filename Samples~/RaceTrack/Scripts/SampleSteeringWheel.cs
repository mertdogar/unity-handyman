using UnityEngine;

namespace Handyman.Samples.RaceTrack
{
    // Turns a vehicle's steering wheel with its steering, and gives a driver's hands two grips on the rim.
    // Runs before SampleWalker so the hands follow the wheel in the same frame.
    [DefaultExecutionOrder(-10)]
    public sealed class SampleSteeringWheel : MonoBehaviour
    {
        public Vehicle vehicle;
        [Tooltip("Turns about its local up axis.")]
        public Transform wheel;
        [Tooltip("Steering wheel degrees per degree the road wheels turn.")]
        public float ratio = 2;
        public Transform leftGrip, rightGrip;

        Quaternion rest;

        void Awake() => rest = wheel.localRotation;

        void LateUpdate() => wheel.localRotation = rest * Quaternion.Euler(0, -vehicle.SteerAngle * ratio, 0);
    }
}
