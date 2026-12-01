using NUnit.Framework;
using UnityEngine.InputSystem;

namespace Handyman.Tests
{
    public class BuildInputTests : InputTestFixture
    {
        [Test]
        public void KeysAreIdleWhileTheKeyboardIsTakenAndThePointerStaysLive()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var input = new BuildInput(null);
            input.Enable();

            input.KeyboardTaken = true;
            Press(keyboard.tabKey);
            Press(keyboard.wKey);
            Press(mouse.leftButton);
            Assert.IsFalse(input.Pressed("ToggleBuildMode"));
            Assert.AreEqual(default(UnityEngine.Vector2), input.Vector("Move"));
            Assert.IsTrue(input.Pressed("Click"));

            input.KeyboardTaken = false;
            Assert.IsTrue(input.Held("ToggleBuildMode"));
            Assert.AreNotEqual(default(UnityEngine.Vector2), input.Vector("Move"));
            input.Disable();
        }
    }
}
