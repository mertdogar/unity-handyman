using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman
{
    // The actions a player drives with, looked up by name. Pass your own InputActionAsset to rebind them;
    // it must contain an action for every name in Names.
    public sealed class DriverActions
    {
        public static readonly string[] Names = { "Throttle", "Brake", "Steer", "Handbrake" };

        // Below this forward speed (m/s), Brake with the throttle released drives backwards.
        public const float ReverseBelow = 1;

        readonly InputAction throttle, brake, steer, handbrake;
        public InputActionAsset Asset { get; }

        public DriverActions(InputActionAsset asset)
        {
            Asset = asset ? asset : CreateDefaults();
            throttle = Asset.FindAction("Throttle", throwIfNotFound: true);
            brake = Asset.FindAction("Brake", throwIfNotFound: true);
            steer = Asset.FindAction("Steer", throwIfNotFound: true);
            handbrake = Asset.FindAction("Handbrake", throwIfNotFound: true);
        }

        public void Enable() => Asset.Enable();
        public void Disable() => Asset.Disable();

        public DriverInput Read(float forwardSpeed)
        {
            float t = throttle.ReadValue<float>(), b = brake.ReadValue<float>();
            bool reverse = t == 0 && b > 0 && forwardSpeed < ReverseBelow;
            return new DriverInput(reverse ? -b : t, reverse ? 0 : b, steer.ReadValue<float>(), handbrake.IsPressed());
        }

        public static InputActionAsset CreateDefaults()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "Handyman Driving (defaults)";
            var map = asset.AddActionMap("Drive");

            void Pedal(string name, params string[] paths)
            {
                var a = map.AddAction(name, InputActionType.Value, expectedControlLayout: "Axis");
                foreach (var p in paths) a.AddBinding(p);
            }
            Pedal("Throttle", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/rightTrigger");
            Pedal("Brake", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/leftTrigger");

            var steer = map.AddAction("Steer", InputActionType.Value, expectedControlLayout: "Axis");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
            steer.AddBinding("<Gamepad>/leftStick/x");

            var handbrake = map.AddAction("Handbrake", InputActionType.Button);
            handbrake.AddBinding("<Keyboard>/space");
            handbrake.AddBinding("<Gamepad>/buttonSouth");
            return asset;
        }
    }
}
