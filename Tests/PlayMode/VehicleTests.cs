using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Handyman.Tests
{
    public class VehicleTests
    {
        readonly List<Object> made = new();

        [SetUp]
        public void SetUp() => Time.captureDeltaTime = Time.fixedDeltaTime;

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0;
            foreach (var o in made) Object.Destroy(o);
            made.Clear();
        }

        GameObject Ground(Vector3 centre, Vector3 size, float friction = -1)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.position = centre - Vector3.up * size.y / 2;
            g.transform.localScale = size;
            if (friction >= 0)
            {
                var m = new PhysicsMaterial { dynamicFriction = friction, staticFriction = friction };
                g.GetComponent<Collider>().sharedMaterial = m;
                made.Add(m);
            }
            made.Add(g);
            return g;
        }

        // Lift raises the wheels and body above the origin, as a placeable's prefab has its origin on the floor.
        Vehicle Car(Vector3 position, float lift = 0, Transform parent = null)
        {
            var go = new GameObject("Car");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 0.25f + lift, 0);
            box.size = new Vector3(1.8f, 0.6f, 4.2f);
            go.AddComponent<Rigidbody>().mass = 1200;
            foreach (var x in new[] { -0.8f, 0.8f })
            foreach (var z in new[] { -1.4f, 1.4f })
            {
                var w = new GameObject("Wheel").AddComponent<VehicleWheel>();
                w.transform.SetParent(go.transform, false);
                w.transform.localPosition = new Vector3(x, lift, z);
                w.steer = z > 0;
                w.drive = w.handbrake = z < 0;
            }
            var car = go.AddComponent<Vehicle>();
            go.SetActive(true);
            go.GetComponent<Rigidbody>().centerOfMass = Vector3.zero;
            made.Add(go);
            return car;
        }

        static IEnumerator Run(float seconds, params (Vehicle car, DriverInput input)[] drives)
        {
            foreach (var (car, input) in drives) car.Input = input;
            float end = Time.fixedTime + seconds;
            while (Time.fixedTime < end) yield return new WaitForFixedUpdate();
        }

        static float Yaw(Vehicle car) => Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), Vector3.up);

        [UnityTest]
        public IEnumerator SettlesOnItsSuspension()
        {
            Ground(Vector3.zero, new Vector3(100, 1, 100));
            var car = Car(Vector3.up);
            yield return Run(4, (car, default));

            Assert.IsTrue(car.Wheels.All(w => w.Grounded));
            Assert.Less(car.GetComponent<Rigidbody>().linearVelocity.magnitude, 0.05f);
            foreach (var w in car.Wheels) Assert.AreEqual(1200 * 9.81f / 4, w.Load, 1200 * 9.81f / 4 * 0.2f);
            Assert.That(car.transform.position.y, Is.InRange(0.35f, 0.65f));
        }

        [UnityTest]
        public IEnumerator AcceleratesBrakesAndStops()
        {
            Ground(Vector3.zero, new Vector3(400, 1, 400));
            var car = Car(Vector3.up);
            yield return Run(1, (car, default));

            yield return Run(3, (car, new DriverInput(throttle: 1)));
            Assert.Greater(car.ForwardSpeed, 10);
            Assert.Greater(car.transform.position.z, 10);

            yield return Run(3, (car, new DriverInput(brake: 1)));
            Assert.Less(Mathf.Abs(car.ForwardSpeed), 0.1f);
            Assert.Greater(car.transform.up.y, 0.95f);
        }

        [UnityTest]
        public IEnumerator ReversesUnderNegativeThrottle()
        {
            Ground(Vector3.zero, new Vector3(100, 1, 100));
            var car = Car(Vector3.up);
            yield return Run(1, (car, default));
            yield return Run(2, (car, new DriverInput(throttle: -1)));
            Assert.Less(car.ForwardSpeed, -3);
            Assert.Less(car.transform.position.z, -2);
        }

        [UnityTest]
        public IEnumerator TurnsUnderSteer()
        {
            Ground(Vector3.zero, new Vector3(400, 1, 400));
            var right = Car(new Vector3(-50, 1, 0));
            var left = Car(new Vector3(50, 1, 0));
            yield return Run(1, (right, default), (left, default));
            yield return Run(3, (right, new DriverInput(throttle: 0.6f, steer: 1)), (left, new DriverInput(throttle: 0.6f, steer: -1)));

            Assert.Greater(Yaw(right), 30);
            Assert.Less(Yaw(left), -30);
            Assert.Greater(right.transform.up.y, 0.9f);
            Assert.Greater(left.transform.up.y, 0.9f);
        }

        [UnityTest]
        public IEnumerator HandbrakeLocksTheRearAndSlides()
        {
            Ground(Vector3.zero, new Vector3(400, 1, 400));
            var held = Car(new Vector3(-50, 1, 0));
            var free = Car(new Vector3(50, 1, 0));
            yield return Run(1, (held, default), (free, default));
            yield return Run(3, (held, new DriverInput(throttle: 1)), (free, new DriverInput(throttle: 1)));
            yield return Run(1.5f, (held, new DriverInput(steer: 0.5f, handbrake: true)), (free, new DriverInput(steer: 0.5f)));

            Assert.Less(held.ForwardSpeed, free.ForwardSpeed - 3);
            Assert.Greater(held.transform.up.y, 0.9f);
        }

        [UnityTest]
        public IEnumerator EachWheelGripsWithTheMaterialUnderIt()
        {
            Ground(new Vector3(-25, 0, 0), new Vector3(50, 1, 100), 0.1f);
            Ground(new Vector3(25, 0, 0), new Vector3(50, 1, 100));
            var car = Car(Vector3.up);
            yield return Run(2, (car, default));

            foreach (var w in car.Wheels)
                Assert.AreEqual(w.transform.position.x < 0 ? 0.1f : Vehicle.DefaultGrip, w.Grip, 1e-5f);
        }

        [UnityTest]
        public IEnumerator GripsLessOnALowFrictionMaterial()
        {
            Ground(new Vector3(-100, 0, 0), new Vector3(100, 1, 400));
            Ground(new Vector3(100, 0, 0), new Vector3(100, 1, 400), 0.1f);
            var road = Car(new Vector3(-100, 1, 0));
            var ice = Car(new Vector3(100, 1, 0));
            yield return Run(1, (road, default), (ice, default));
            yield return Run(2, (road, new DriverInput(throttle: 1)), (ice, new DriverInput(throttle: 1)));

            Assert.Less(ice.ForwardSpeed, road.ForwardSpeed * 0.5f);
        }

        [UnityTest]
        public IEnumerator EnteringBuildModeBringsADrivenVehicleBackToWhereItIsParkedAndStopsIt()
        {
            Ground(Vector3.zero, new Vector3(400, 1, 400));
            var shelf = new GameObject("Prefabs");
            shelf.SetActive(false);
            made.Add(shelf);
            var prefab = Car(Vector3.zero, 0.5f, shelf.transform);
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            var catalog = ScriptableObject.CreateInstance<Catalog>();
            catalog.placeables.Add(new Placeable { id = "car", prefab = prefab.gameObject });
            made.Add(catalog);

            var root = new GameObject("Layout");
            root.SetActive(false);
            made.Add(root);
            var view = root.AddComponent<LayoutView>();
            view.Catalog = catalog;
            var id = view.History.Execute(new PlaceObject("car", new Vector2(3, 4), 90)).ObjectId;
            var controller = root.AddComponent<BuildModeController>();
            controller.View = view;
            controller.StartInBuildMode = false;
            // As a host turns its driver off on entering Build mode.
            controller.Entered += () => view.GetInstance(id).GetComponent<Vehicle>().Input = default;
            root.SetActive(true);
            var car = view.GetInstance(id).GetComponent<Vehicle>();
            var body = car.GetComponent<Rigidbody>();

            var saved = view.Save();
            int changes = 0;
            view.History.Changed += () => changes++;
            yield return Run(1, (car, default));
            yield return Run(2, (car, new DriverInput(throttle: 1, steer: 0.5f)));
            Assert.Greater(Vector3.Distance(car.transform.position, new Vector3(3, 0, 4)), 5);
            Assert.AreEqual(0, changes, "driving is not an edit");
            Assert.AreEqual(saved, view.Save());
            Assert.IsFalse(view.History.CanRedo);

            controller.Enter();
            controller.enabled = false;
            Assert.AreSame(car, view.GetInstance(id).GetComponent<Vehicle>());
            Assert.AreEqual(new Vector3(3, 0, 4), car.transform.position);
            Assert.AreEqual(90f, Yaw(car), 1e-3);
            Assert.AreEqual(Vector3.zero, body.linearVelocity);
            Assert.AreEqual(Vector3.zero, body.angularVelocity);

            yield return Run(1);
            Assert.Less(Vector2.Distance(new Vector2(car.transform.position.x, car.transform.position.z), new Vector2(3, 4)), 0.05f);
            Assert.AreEqual(90f, Yaw(car), 1);
            Assert.Less(body.linearVelocity.magnitude, 0.05f);
            Assert.AreEqual(saved, view.Save());
        }

        [UnityTest]
        public IEnumerator AVehiclePlacedWhileTheGameRunsStartsWhereItIsPlaced()
        {
            Ground(Vector3.zero, new Vector3(400, 1, 400));
            var shelf = new GameObject("Prefabs");
            shelf.SetActive(false);
            made.Add(shelf);
            var prefab = Car(Vector3.zero, 0.5f, shelf.transform);
            prefab.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.Interpolate;
            var catalog = ScriptableObject.CreateInstance<Catalog>();
            catalog.placeables.Add(new Placeable { id = "car", prefab = prefab.gameObject });
            made.Add(catalog);
            var root = new GameObject("Layout");
            made.Add(root);
            var view = root.AddComponent<LayoutView>();
            view.Catalog = catalog;

            var id = view.History.Execute(new PlaceObject("car", new Vector2(20, -10), 90)).ObjectId;
            var car = view.GetInstance(id).GetComponent<Vehicle>();
            yield return Run(1, (car, default));
            Assert.Less(Vector2.Distance(new Vector2(car.transform.position.x, car.transform.position.z), new Vector2(20, -10)), 0.05f);
            Assert.AreEqual(90f, Yaw(car), 1);
        }

        // Drives along the road on the Z axis through the junction at the origin, with nothing under the roads.
        IEnumerator DriveThroughAJunction(params (Vector2 from, Vector2 to)[] roads)
        {
            var root = new GameObject("Layout");
            made.Add(root);
            var view = root.AddComponent<LayoutView>();
            foreach (var (from, to) in roads) view.History.Execute(new AddRoad(from, to, 6));
            Assert.IsNotNull(view.GetInstance(view.Layout.FindNode(Vector2.zero, Layout.Epsilon).Id), "a junction is built");
            var car = Car(new Vector3(0, 1, -25));
            yield return Run(1, (car, default));

            car.Input = new DriverInput(throttle: 0.5f);
            bool crossed = false;
            float low = float.MaxValue, high = float.MinValue, end = Time.fixedTime + 15;
            while (car.transform.position.z < 15 && Time.fixedTime < end)
            {
                yield return new WaitForFixedUpdate();
                foreach (var w in car.Wheels)
                {
                    Assert.IsTrue(w.Grounded, $"{w.name} at {w.transform.position}");
                    var on = w.Surface.GetComponentInParent<LayoutElement>();
                    Assert.IsTrue(on && on.Kind is LayoutElementKind.Road or LayoutElementKind.Junction, $"{w.name} on {w.Surface.name}");
                    crossed |= on.Kind == LayoutElementKind.Junction;
                }
                if (Mathf.Abs(car.transform.position.z) < 8)
                {
                    low = Mathf.Min(low, car.transform.position.y);
                    high = Mathf.Max(high, car.transform.position.y);
                }
            }
            Assert.Greater(car.transform.position.z, 15);
            Assert.IsTrue(crossed, "the wheels drove over the junction");
            Assert.Less(high - low, 0.02f, "no drop at the seams");
            Assert.Less(Mathf.Abs(car.transform.position.x), 0.5f);
        }

        [UnityTest]
        public IEnumerator DrivesStraightThroughATJunction() =>
            DriveThroughAJunction((new Vector2(0, -40), new Vector2(0, 40)), (Vector2.zero, new Vector2(20, 0)));

        [UnityTest]
        public IEnumerator DrivesStraightThroughAnXJunction() =>
            DriveThroughAJunction((new Vector2(-30, 0), new Vector2(30, 0)), (new Vector2(0, -40), Vector2.zero), (Vector2.zero, new Vector2(0, 40)));

        [UnityTest]
        public IEnumerator WheelsGripWithTheirRoadStyleOnTheRoadAndTheGroundOffIt()
        {
            Ground(Vector3.zero, new Vector3(100, 1, 100), 0.3f);
            var style = ScriptableObject.CreateInstance<RoadStyle>();
            style.physicsMaterial = new PhysicsMaterial { dynamicFriction = 1, staticFriction = 1 };
            made.Add(style.physicsMaterial);
            made.Add(style);
            var root = new GameObject("Layout");
            made.Add(root);
            var view = root.AddComponent<LayoutView>();
            view.DefaultRoadStyle = style;
            var road = view.History.Execute(new AddRoad(new Vector2(-1.5f, -10), new Vector2(-1.5f, 10), 3)).RoadId;
            var car = Car(Vector3.up);
            yield return Run(2, (car, default));

            foreach (var w in car.Wheels)
            {
                bool onRoad = w.transform.position.x < 0;
                Assert.AreEqual(onRoad ? 1 : 0.3f, w.Grip, 1e-5f);
                var element = w.Surface.GetComponentInParent<LayoutElement>();
                Assert.AreEqual(onRoad ? road : null, element ? element.Id : null);
            }
        }
    }
}
