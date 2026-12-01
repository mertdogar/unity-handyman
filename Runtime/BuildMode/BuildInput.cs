using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman
{
    // The actions Build mode reads, looked up by name. Pass your own InputActionAsset to rebind them;
    // it must contain an action for every name in Names.
    public sealed class BuildInput
    {
        public static readonly string[] Names =
        {
            "Point", "PointerDelta", "Click", "Orbit", "Pan", "Scroll", "Move", "Rotate", "Zoom",
            "Fine", "Alt", "Command", "NudgeUp", "NudgeDown", "NudgeLeft", "NudgeRight",
            "Delete", "Undo", "Duplicate", "RotateLeft", "RotateRight", "Grow", "Shrink", "Wider", "Narrower",
            "Raise", "Lower", "ToggleDoor", "FlipHinge", "FlipSwing", "Tool1", "Tool2", "Tool3", "Tool4", "Tool5", "ToggleBuildMode", "Cancel",
        };

        readonly Dictionary<string, InputAction> actions = new();
        public InputActionAsset Asset { get; }

        public BuildInput(InputActionAsset asset)
        {
            Asset = asset ? asset : CreateDefaults();
            foreach (var n in Names) actions[n] = Asset.FindAction(n, throwIfNotFound: true);
        }

        public void Enable() => Asset.Enable();
        public void Disable() => Asset.Disable();

        // While true, actions driven by a keyboard read as idle, e.g. while a text field has the keyboard.
        public bool KeyboardTaken { get; set; }

        public bool Pressed(string name) => Live(name) && actions[name].WasPressedThisFrame();
        public bool Released(string name) => Live(name) && actions[name].WasReleasedThisFrame();
        public bool Held(string name) => Live(name) && actions[name].IsPressed();
        public Vector2 Vector(string name) => Live(name) ? actions[name].ReadValue<Vector2>() : default;
        public float Axis(string name) => Live(name) ? actions[name].ReadValue<float>() : 0;

        bool Live(string name) => !KeyboardTaken || actions[name].activeControl?.device is not Keyboard;

        public static InputActionAsset CreateDefaults()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "Handyman Build Mode (defaults)";
            var map = asset.AddActionMap("Build");

            void Button(string name, params string[] paths)
            {
                var a = map.AddAction(name, InputActionType.Button);
                foreach (var p in paths) a.AddBinding(p);
            }
            void WithCommand(string name, string key)
            {
                var a = map.AddAction(name, InputActionType.Button);
                foreach (var mod in new[] { "<Keyboard>/ctrl", "<Keyboard>/leftMeta", "<Keyboard>/rightMeta" })
                    a.AddCompositeBinding("OneModifier").With("Modifier", mod).With("Binding", key);
            }

            map.AddAction("Point", InputActionType.Value, "<Pointer>/position", expectedControlLayout: "Vector2");
            map.AddAction("PointerDelta", InputActionType.Value, "<Pointer>/delta", expectedControlLayout: "Vector2");
            map.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll", expectedControlLayout: "Vector2");
            Button("Click", "<Mouse>/leftButton", "<Pen>/tip", "<Touchscreen>/primaryTouch/press");
            Button("Orbit", "<Mouse>/rightButton");
            Button("Pan", "<Mouse>/middleButton");

            map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2")
                .AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            map.AddAction("Rotate", InputActionType.Value, expectedControlLayout: "Axis")
                .AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/q").With("Negative", "<Keyboard>/e");
            map.AddAction("Zoom", InputActionType.Value, expectedControlLayout: "Axis")
                .AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/r").With("Negative", "<Keyboard>/f");

            Button("Fine", "<Keyboard>/shift");
            Button("Alt", "<Keyboard>/alt");
            Button("Command", "<Keyboard>/ctrl", "<Keyboard>/leftMeta", "<Keyboard>/rightMeta");
            Button("NudgeUp", "<Keyboard>/upArrow");
            Button("NudgeDown", "<Keyboard>/downArrow");
            Button("NudgeLeft", "<Keyboard>/leftArrow");
            Button("NudgeRight", "<Keyboard>/rightArrow");
            Button("Delete", "<Keyboard>/delete", "<Keyboard>/backspace");
            WithCommand("Undo", "<Keyboard>/z");
            WithCommand("Duplicate", "<Keyboard>/d");
            Button("RotateLeft", "<Keyboard>/z");
            Button("RotateRight", "<Keyboard>/x");
            Button("Grow", "<Keyboard>/equals", "<Keyboard>/numpadPlus");
            Button("Shrink", "<Keyboard>/minus", "<Keyboard>/numpadMinus");
            Button("Wider", "<Keyboard>/rightBracket");
            Button("Narrower", "<Keyboard>/leftBracket");
            Button("Raise", "<Keyboard>/pageUp");
            Button("Lower", "<Keyboard>/pageDown");
            Button("ToggleDoor", "<Keyboard>/t");
            Button("FlipHinge", "<Keyboard>/h");
            Button("FlipSwing", "<Keyboard>/j");
            for (int i = 1; i <= 5; i++) Button($"Tool{i}", $"<Keyboard>/digit{i}");
            Button("ToggleBuildMode", "<Keyboard>/tab");
            Button("Cancel", "<Keyboard>/escape");
            return asset;
        }
    }
}
