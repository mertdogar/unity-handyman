using UnityEngine;

namespace Handyman.Samples.RaceTrack
{
    // Turns a vehicle's steering wheel with its steering and tilts its pedals with throttle and brake, and gives a
    // driver's hands and feet a place on each. Runs before SampleWalker so the limbs follow in the same frame.
    [DefaultExecutionOrder(-10)]
    public sealed class SampleKartControls : MonoBehaviour
    {
        public Vehicle vehicle;
        [Tooltip("Turns about its local up axis.")]
        public Transform wheel;
        [Tooltip("Steering wheel degrees per degree the road wheels turn.")]
        public float ratio = 2;
        public Transform leftGrip, rightGrip;
        [Tooltip("Tilt about their local right axis.")]
        public Transform brakePedal, throttlePedal;
        [Tooltip("Degrees a pedal tilts when pressed fully.")]
        public float pedalTravel = 25;
        public Transform leftFoot, rightFoot;

        Quaternion wheelRest, brakeRest, throttleRest;

        void Awake()
        {
            wheelRest = wheel.localRotation;
            brakeRest = brakePedal.localRotation;
            throttleRest = throttlePedal.localRotation;
        }

        void LateUpdate()
        {
            var input = vehicle.Input;
            wheel.localRotation = wheelRest * Quaternion.Euler(0, -vehicle.SteerAngle * ratio, 0);
            brakePedal.localRotation = brakeRest * Quaternion.Euler(input.Brake * pedalTravel, 0, 0);
            throttlePedal.localRotation = throttleRest * Quaternion.Euler(Mathf.Abs(input.Throttle) * pedalTravel, 0, 0);
        }
    }
}
