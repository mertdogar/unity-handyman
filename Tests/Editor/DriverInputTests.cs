using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman.Tests
{
    public class DriverInputTests : InputTestFixture
    {
        [Test]
        public void ValuesAreClamped()
        {
            var input = new DriverInput(2, -1, -3, true);
            Assert.AreEqual(1, input.Throttle);
            Assert.AreEqual(0, input.Brake);
            Assert.AreEqual(-1, input.Steer);
            Assert.IsTrue(input.Handbrake);
        }

        [Test]
        public void AnyCodeCanDriveAVehicle()
        {
            var go = new GameObject("Vehicle");
            var vehicle = go.AddComponent<Vehicle>();
            vehicle.Input = new DriverInput(throttle: 0.5f, steer: -1);
            Assert.AreEqual(0.5f, vehicle.Input.Throttle);
            Assert.AreEqual(-1, vehicle.Input.Steer);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void KeysDriveSteerAndHandbrake()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var actions = new DriverActions(null);
            actions.Enable();

            Press(keyboard.wKey);
            Press(keyboard.dKey);
            Press(keyboard.spaceKey);
            var input = actions.Read(0);
            Assert.AreEqual(1, input.Throttle);
            Assert.AreEqual(0, input.Brake);
            Assert.AreEqual(1, input.Steer);
            Assert.IsTrue(input.Handbrake);

            Release(keyboard.dKey);
            Press(keyboard.aKey);
            Assert.AreEqual(-1, actions.Read(0).Steer);
            actions.Disable();
        }

        [Test]
        public void BrakeSlowsAMovingVehicleAndReversesAStoppedOne()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var actions = new DriverActions(null);
            actions.Enable();

            Press(keyboard.sKey);
            var moving = actions.Read(10);
            Assert.AreEqual(0, moving.Throttle);
            Assert.AreEqual(1, moving.Brake);

            var stopped = actions.Read(0);
            Assert.AreEqual(-1, stopped.Throttle);
            Assert.AreEqual(0, stopped.Brake);
            actions.Disable();
        }

        [Test]
        public void GamepadTriggersAndStickDrive()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var actions = new DriverActions(null);
            actions.Enable();

            Set(gamepad.rightTrigger, 0.5f);
            Set(gamepad.leftStick, new Vector2(-0.75f, 0));
            var input = actions.Read(0);
            Assert.AreEqual(0.5f, input.Throttle, 0.01f);
            Assert.Less(input.Steer, -0.5f);
            actions.Disable();
        }

        [Test]
        public void GripIsTheFrictionOfThePhysicsMaterialUnderTheWheel()
        {
            var go = new GameObject("Ground");
            var ground = go.AddComponent<BoxCollider>();
            Assert.AreEqual(Vehicle.DefaultGrip, Vehicle.GripOf(ground));

            var ice = new PhysicsMaterial { dynamicFriction = 0.1f, staticFriction = 0.1f };
            ground.sharedMaterial = ice;
            Assert.AreEqual(0.1f, Vehicle.GripOf(ground), 1e-5f);

            Object.DestroyImmediate(go);
            Object.DestroyImmediate(ice);
        }
    }
}
