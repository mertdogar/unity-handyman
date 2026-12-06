using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman
{
    // Drives the Vehicle on this GameObject from Input System actions. Disable it to hand the vehicle to other code.
    [RequireComponent(typeof(Vehicle))]
    public sealed class PlayerDriver : MonoBehaviour
    {
        [Tooltip("Optional. Defaults to DriverActions.CreateDefaults().")]
        [SerializeField] InputActionAsset actions;

        Vehicle vehicle;
        DriverActions input;

        void Awake()
        {
            vehicle = GetComponent<Vehicle>();
            input = new DriverActions(actions);
        }

        void OnEnable() => input.Enable();

        void OnDisable()
        {
            input.Disable();
            vehicle.Input = default;
        }

        void Update() => vehicle.Input = input.Read(vehicle.ForwardSpeed);
    }
}
