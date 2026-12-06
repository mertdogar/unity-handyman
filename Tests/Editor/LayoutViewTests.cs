using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Handyman.Tests
{
    public class LayoutViewTests
    {
        GameObject root, prefab;
        LayoutView view;
        Catalog catalog;
        LayoutHistory H => view.History;

        [SetUp]
        public void SetUp()
        {
            prefab = new GameObject("SofaPrefab");
            catalog = ScriptableObject.CreateInstance<Catalog>();
            catalog.placeables.Add(new Placeable { id = "sofa", prefab = prefab, size = new Vector3(2, 0.8f, 0.9f) });
            root = new GameObject("Layout");
            view = root.AddComponent<LayoutView>();
            view.Catalog = catalog;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(catalog);
        }

        LayoutElement[] Elements(LayoutElementKind kind) =>
            root.GetComponentsInChildren<LayoutElement>(true).Where(e => e.Kind == kind && e.gameObject.activeInHierarchy).ToArray();

        string WallWithDoor()
        {
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            return H.Execute(new AddOpening(w, OpeningKind.Door, new OpeningShape { Offset = 1, Width = 1, Height = 2.1f })).OpeningId;
        }

        Collider Blocker(string doorId) =>
            Elements(LayoutElementKind.Opening).Single(e => e.Id == doorId).GetComponents<BoxCollider>().Single(c => !c.isTrigger);

        [Test]
        public void EachWallBecomesOneMeshWithOneColliderPerSolidPiece()
        {
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            H.Execute(new AddOpening(w, OpeningKind.Window, new OpeningShape { Offset = 1, Width = 1, Height = 1, Sill = 1 }));
            var wall = Elements(LayoutElementKind.Wall).Single();
            Assert.AreEqual(w, wall.Id);
            Assert.NotNull(wall.GetComponent<MeshFilter>().sharedMesh);
            int pieces = LayoutGeometry.SolidPieces(view.Layout, view.Layout.GetWall(w)).Count;
            Assert.AreEqual(pieces, wall.GetComponents<BoxCollider>().Length);
        }

        [Test]
        public void WallsFollowTheLayoutAfterEveryEdit()
        {
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            H.Execute(new AddWall(new Vector2(4, 0), new Vector2(4, 3), 0.2f, 2.7f));
            Assert.AreEqual(2, Elements(LayoutElementKind.Wall).Length);
            H.Execute(new RemoveWall(w));
            Assert.AreEqual(1, Elements(LayoutElementKind.Wall).Length);
            H.Undo();
            Assert.AreEqual(2, Elements(LayoutElementKind.Wall).Length);
        }

        [Test]
        public void ClosedWindowsStillBlockPassage()
        {
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            var id = H.Execute(new AddOpening(w, OpeningKind.Window, new OpeningShape { Offset = 1, Width = 1, Height = 1, Sill = 0 })).OpeningId;
            var window = Elements(LayoutElementKind.Opening).Single(e => e.Id == id);
            Assert.IsTrue(window.GetComponent<BoxCollider>().enabled);
            Assert.IsFalse(window.GetComponent<BoxCollider>().isTrigger);
        }

        [Test]
        public void DoorBlocksUntilFullyOpenAndBlocksAgainAsSoonAsItCloses()
        {
            var d = WallWithDoor();
            Assert.AreEqual(DoorState.Closed, view.GetDoorState(d));
            Assert.IsTrue(Blocker(d).enabled);

            view.OpenDoor(d);
            Assert.AreEqual(DoorState.Opening, view.GetDoorState(d));
            view.StepDoors(LayoutView.DoorSeconds / 2);
            Assert.IsTrue(Blocker(d).enabled);
            view.StepDoors(LayoutView.DoorSeconds);
            Assert.AreEqual(DoorState.Open, view.GetDoorState(d));
            Assert.IsFalse(Blocker(d).enabled);

            view.CloseDoor(d);
            Assert.AreEqual(DoorState.Closing, view.GetDoorState(d));
            Assert.IsTrue(Blocker(d).enabled);
            view.StepDoors(LayoutView.DoorSeconds);
            Assert.AreEqual(DoorState.Closed, view.GetDoorState(d));
        }

        [Test]
        public void ReversingADoorMidSwingContinuesFromWhereItIs()
        {
            var d = WallWithDoor();
            view.OpenDoor(d);
            view.StepDoors(LayoutView.DoorSeconds / 2);
            view.CloseDoor(d);
            view.StepDoors(LayoutView.DoorSeconds / 2 + 0.001f);
            Assert.AreEqual(DoorState.Closed, view.GetDoorState(d));
        }

        [Test]
        public void DoorStateSurvivesUnrelatedEdits()
        {
            var d = WallWithDoor();
            view.OpenDoor(d);
            view.StepDoors(1);
            H.Execute(new PlaceObject("sofa", new Vector2(2, 2)));
            Assert.AreEqual(DoorState.Open, view.GetDoorState(d));
            Assert.IsFalse(Blocker(d).enabled);
        }

        [Test]
        public void DoorStateEventsReportEachTransition()
        {
            var d = WallWithDoor();
            var seen = new System.Collections.Generic.List<DoorState>();
            view.DoorStateChanged += (id, s) => { if (id == d) seen.Add(s); };
            view.ToggleDoor(d);
            view.StepDoors(1);
            view.ToggleDoor(d);
            view.StepDoors(1);
            CollectionAssert.AreEqual(new[] { DoorState.Opening, DoorState.Open, DoorState.Closing, DoorState.Closed }, seen);
        }

        [Test]
        public void UnknownDoorsAreReported()
        {
            WallWithDoor();
            Assert.Throws<LayoutException>(() => view.OpenDoor("door-404"));
        }

        [Test]
        public void PlacedObjectsAreInstantiatedFromTheCatalog()
        {
            prefab.transform.localScale = new Vector3(1, 1, 2);
            var id = H.Execute(new PlaceObject("sofa", new Vector2(1, 2), 90, new Vector3(2, 3, 0.5f), 0.92f)).ObjectId;
            var o = Elements(LayoutElementKind.PlacedObject).Single();
            Assert.AreEqual(id, o.Id);
            Assert.AreEqual(new Vector3(1, 0.92f, 2), o.transform.localPosition);
            Assert.AreEqual(90f, o.transform.localEulerAngles.y, 1e-3);
            Assert.AreEqual(new Vector3(2, 3, 1), o.transform.localScale, "the prefab's own scale times the placed object's");
            Assert.NotNull(o.GetComponent<BoxCollider>(), "prefabs without colliders get a footprint box for picking");
        }

        [Test]
        public void PlaceablesMissingFromTheCatalogAreReported()
        {
            var e = Assert.Throws<LayoutException>(() => H.Execute(new PlaceObject("piano", Vector2.zero)));
            StringAssert.Contains("piano", e.Message);
        }

        [Test]
        public void EditingAnObjectMovesTheSameInstance()
        {
            var id = H.Execute(new PlaceObject("sofa", new Vector2(1, 1))).ObjectId;
            var go = view.GetInstance(id);
            H.Execute(new SetObjectTransform(id, new Vector2(3, 2), 45, Vector3.one * 2, 0.5f));
            Assert.AreSame(go, view.GetInstance(id));
            Assert.AreEqual(new Vector3(3, 0.5f, 2), go.transform.localPosition);
            Assert.AreEqual(Vector3.one * 2, go.transform.localScale);
        }

        [Test]
        public void AnObjectMovedInTheSceneStaysThroughOtherEditsUntilReset()
        {
            var id = H.Execute(new PlaceObject("sofa", new Vector2(1, 1))).ObjectId;
            var go = view.GetInstance(id);
            go.transform.localPosition = new Vector3(5, 0, 5);
            H.Execute(new PlaceObject("sofa", new Vector2(8, 8)));
            H.Undo();
            Assert.AreEqual(new Vector3(5, 0, 5), go.transform.localPosition);

            view.ResetObjects();
            Assert.AreEqual(new Vector3(1, 0, 1), go.transform.localPosition);

            go.transform.localPosition = new Vector3(5, 0, 5);
            H.Execute(new SetObjectTransform(id, new Vector2(3, 2), 0, Vector3.one, 0));
            Assert.AreEqual(new Vector3(3, 0, 2), go.transform.localPosition);
        }

        [Test]
        public void UnrelatedEditsKeepEveryInstance()
        {
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            var d = H.Execute(new AddOpening(w, OpeningKind.Door, new OpeningShape { Offset = 1, Width = 1, Height = 2.1f })).OpeningId;
            var o = H.Execute(new PlaceObject("sofa", new Vector2(2, 2))).ObjectId;
            var (wall, door, obj) = (view.GetInstance(w), view.GetInstance(d), view.GetInstance(o));
            H.Execute(new AddWall(new Vector2(10, 10), new Vector2(14, 10), 0.2f, 2.7f));
            H.Execute(new PlaceObject("sofa", new Vector2(8, 8)));
            Assert.AreSame(wall, view.GetInstance(w));
            Assert.AreSame(door, view.GetInstance(d));
            Assert.AreSame(obj, view.GetInstance(o));
        }

        [Test]
        public void AWallIsRebuiltWhenAJoiningWallChangesItsEnds()
        {
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            var before = view.GetInstance(w);
            H.Execute(new AddWall(new Vector2(4, 0), new Vector2(4, 3), 0.2f, 2.7f));
            Assert.AreNotSame(before, view.GetInstance(w));
            Assert.IsTrue(before == null, "the old wall is destroyed");
            Assert.AreEqual(2, Elements(LayoutElementKind.Wall).Length);
        }

        [Test]
        public void SpawnAndDespawnEventsReportPlacedObjects()
        {
            var spawned = new System.Collections.Generic.List<string>();
            var gone = new System.Collections.Generic.List<string>();
            view.Spawned += e => { if (e.Kind == LayoutElementKind.PlacedObject) spawned.Add(e.Id); };
            view.Despawning += e => { if (e.Kind == LayoutElementKind.PlacedObject) gone.Add(e.Id); };
            var id = H.Execute(new PlaceObject("sofa", Vector2.one)).ObjectId;
            H.Execute(new SetObjectTransform(id, new Vector2(2, 2), 0, Vector3.one, 0));
            H.Execute(new RemoveObject(id));
            H.Undo();
            CollectionAssert.AreEqual(new[] { id, id }, spawned);
            CollectionAssert.AreEqual(new[] { id }, gone);
        }

        [Test]
        public void AReusedIdWithAnotherPlaceableGetsItsOwnPrefab()
        {
            var lampPrefab = new GameObject("LampPrefab");
            lampPrefab.AddComponent<Light>();
            catalog.placeables.Add(new Placeable { id = "lamp", prefab = lampPrefab, size = Vector3.one });
            try
            {
                var sofa = H.Execute(new PlaceObject("sofa", Vector2.one)).ObjectId;
                H.Undo();
                var lamp = H.Execute(new PlaceObject("lamp", Vector2.one)).ObjectId;
                Assert.AreEqual(sofa, lamp, "undo frees the id for reuse");
                Assert.NotNull(view.GetInstance(lamp).GetComponent<Light>());
            }
            finally { Object.DestroyImmediate(lampPrefab); }
        }

        // A style whose models are unit cubes, so fitted sizes are easy to check.
        WallStyle ModelStyle(bool window = false, bool door = false, bool frame = false)
        {
            var style = ScriptableObject.CreateInstance<WallStyle>();
            GameObject Cube(string name)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.name = name;
                Object.DestroyImmediate(c.GetComponent<Collider>());
                models.Add(c);
                return c;
            }
            if (window) style.windowPrefab = Cube("WindowModel");
            if (door) style.doorPrefab = Cube("DoorModel");
            if (frame) style.doorFramePrefab = Cube("FrameModel");
            models.Add(style);
            view.DefaultStyle = style;
            return style;
        }

        readonly System.Collections.Generic.List<Object> models = new();

        [TearDown]
        public void DestroyModels()
        {
            foreach (var m in models) Object.DestroyImmediate(m);
            models.Clear();
        }

        static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        [Test]
        public void AWindowModelFillsTheOpeningInsteadOfTheGeneratedGlass()
        {
            ModelStyle(window: true);
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            var id = H.Execute(new AddOpening(w, OpeningKind.Window, new OpeningShape { Offset = 1, Width = 1.2f, Height = 1, Sill = 0.9f })).OpeningId;
            var window = view.GetInstance(id);
            var renderers = window.GetComponentsInChildren<Renderer>();
            Assert.AreEqual(1, renderers.Length, "only the model, no generated glass or sill");
            var b = WorldBounds(window);
            Assert.AreEqual(1.6f, b.center.x, 1e-4, "centred in the hole");
            Assert.AreEqual(1.4f, b.center.y, 1e-4);
            Assert.AreEqual(0f, b.center.z, 1e-4);
            Assert.AreEqual(1.2f, b.size.x, 1e-4);
            Assert.AreEqual(1f, b.size.y, 1e-4);
            Assert.AreEqual(0.2f, b.size.z, 1e-4);
        }

        [Test]
        public void ADoorModelSwingsOnTheHingeAndAFrameStaysInTheDoorway()
        {
            ModelStyle(door: true, frame: true);
            var d = WallWithDoor();
            var door = view.GetInstance(d);
            var leaf = door.GetComponentsInChildren<Renderer>().Single(r => r.name.StartsWith("DoorModel"));
            var frame = door.GetComponentsInChildren<Renderer>().Single(r => r.name.StartsWith("FrameModel"));
            Assert.IsTrue(leaf.transform.IsChildOf(door.transform.Find("Hinge")), "the leaf turns with the hinge");
            Assert.IsFalse(frame.transform.IsChildOf(door.transform.Find("Hinge")));
            Assert.AreEqual(1f, frame.bounds.size.x, 1e-4, "the frame fills the doorway's width");
            Assert.AreEqual(2.1f, frame.bounds.size.y, 1e-4);

            float closedWidth = leaf.bounds.size.x;
            view.OpenDoor(d);
            view.StepDoors(1);
            Assert.Less(leaf.bounds.size.x, closedWidth / 2, "an open leaf stands across the wall");
        }

        [Test]
        public void ADoorHingedAtTheEndMirrorsItsModel()
        {
            ModelStyle(door: true);
            var w = H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f)).WallId;
            var d = H.Execute(new AddOpening(w, OpeningKind.Door, new OpeningShape { Offset = 1, Width = 1, Height = 2.1f, HingeAtEnd = true })).OpeningId;
            var leaf = view.GetInstance(d).GetComponentsInChildren<Renderer>().Single(r => r.name.StartsWith("DoorModel"));
            Assert.Less(leaf.transform.parent.localScale.x, 0);
            Assert.AreEqual(1.5f, leaf.bounds.center.x, 0.02f, "still fills the doorway");
        }

        [Test]
        public void UsingAnotherHistoryUpdatesTheViewById()
        {
            var keep = H.Execute(new PlaceObject("sofa", Vector2.one)).ObjectId;
            var gone = H.Execute(new PlaceObject("sofa", new Vector2(3, 3))).ObjectId;
            var door = WallWithDoor();
            view.OpenDoor(door);
            var instance = view.GetInstance(keep);
            var wall = Elements(LayoutElementKind.Wall).Single().gameObject;

            var next = new LayoutHistory(view.Layout);
            next.Execute(new RemoveObject(gone));
            view.Use(next);

            Assert.AreSame(instance, view.GetInstance(keep));
            Assert.AreSame(wall, Elements(LayoutElementKind.Wall).Single().gameObject);
            Assert.IsNull(view.GetInstance(gone));
            Assert.AreNotEqual(DoorState.Closed, view.GetDoorState(door));
        }

        [Test]
        public void LoadingReplacesEveryElementAndClosesDoors()
        {
            var keep = H.Execute(new PlaceObject("sofa", Vector2.one)).ObjectId;
            var door = WallWithDoor();
            view.OpenDoor(door);
            var instance = view.GetInstance(keep);
            view.Load(view.Save());
            Assert.AreNotSame(instance, view.GetInstance(keep));
            Assert.AreEqual(DoorState.Closed, view.GetDoorState(door));
        }

        [Test]
        public void AHistoryKeepsTheLayoutItStartedFrom()
        {
            var start = new Layout();
            var h = new LayoutHistory(start);
            h.Execute(new PlaceObject("sofa", Vector2.one));
            Assert.IsEmpty(h.Start.Objects);
            Assert.AreNotSame(h.Start, h.Start);
        }

        [Test]
        public void LoadingASaveWithAnUnknownPlaceableKeepsTheCurrentLayout()
        {
            var keep = H.Execute(new PlaceObject("sofa", Vector2.one)).ObjectId;
            var instance = view.GetInstance(keep);
            var other = new LayoutHistory();
            other.Execute(new PlaceObject("piano", Vector2.zero));
            var e = Assert.Throws<LayoutException>(() => view.Load(LayoutJson.ToJson(other.Layout)));
            StringAssert.Contains("piano", e.Message);
            Assert.AreSame(instance, view.GetInstance(keep), "the current layout is still showing");
            Assert.AreEqual(keep, view.Layout.Objects.Single().Id);
        }

        [Test]
        public void TheAutomaticColliderIsThePlaceableSizeWhenThePrefabRootIsScaled()
        {
            prefab.transform.localScale = Vector3.one * 0.01f;
            var id = H.Execute(new PlaceObject("sofa", Vector2.zero)).ObjectId;
            var box = view.GetInstance(id).GetComponent<BoxCollider>();
            Assert.That(Vector3.Scale(box.size, box.transform.lossyScale), Is.EqualTo(new Vector3(2, 0.8f, 0.9f)).Using(Vector3EqualityComparer.Instance));
        }

        GameObject AnimatedPrefab()
        {
            var go = new GameObject("Animated");
            var anim = go.AddComponent<Animation>();
            foreach (var name in new[] { "Idle", "Wave" })
            {
                var clip = new AnimationClip { name = name, legacy = true };
                clip.SetCurve("", typeof(Transform), "localPosition.y", AnimationCurve.Linear(0, 0, 1, 0));
                anim.AddClip(clip, name);
            }
            anim.clip = anim.GetClip("Idle");
            catalog.placeables.Add(new Placeable { id = "dancer", prefab = go, size = Vector3.one });
            return go;
        }

        [Test]
        public void APlacedObjectPlaysTheClipItsAnimationDataNames()
        {
            var animated = AnimatedPrefab();
            try
            {
                var id = H.Execute(new PlaceObject("dancer", Vector2.zero)).ObjectId;
                CollectionAssert.AreEquivalent(new[] { "Idle", "Wave" }, view.GetAnimations(id));
                Assert.AreEqual("Idle", view.GetAnimation(id), "no data plays the default clip");

                H.Execute(new SetData(id, LayoutView.AnimationKey, "Wave"));
                Assert.AreEqual("Wave", view.GetAnimation(id));
                Assert.IsTrue(view.GetInstance(id).GetComponent<Animation>().IsPlaying("Wave"));

                H.Execute(new SetData(id, LayoutView.AnimationKey, "Moonwalk"));
                Assert.AreEqual("Idle", view.GetAnimation(id), "an unknown clip falls back to the default");

                H.Undo();
                Assert.AreEqual("Wave", view.GetAnimation(id));
            }
            finally { Object.DestroyImmediate(animated); }
        }

        [Test]
        public void ObjectsWithoutAnAnimationHaveNoClips()
        {
            var id = H.Execute(new PlaceObject("sofa", Vector2.zero)).ObjectId;
            CollectionAssert.IsEmpty(view.GetAnimations(id));
            Assert.IsNull(view.GetAnimation(id));
        }

        [Test]
        public void WallsWithAnUnknownStyleAreReported()
        {
            Assert.Throws<LayoutException>(() => H.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f, "marble")));
        }

        [Test]
        public void EachRoadIsAFlatMeshWithAColliderThatRaycastsReportAsARoad()
        {
            var id = H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6)).RoadId;
            var road = Elements(LayoutElementKind.Road).Single();
            Assert.AreEqual(id, road.Id);
            var bounds = road.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(10f, bounds.size.x, 1e-3);
            Assert.AreEqual(6f, bounds.size.z, 1e-3);
            Assert.Less(bounds.size.y, 0.05f);
            Assert.AreEqual(1, road.GetComponents<Collider>().Length);

            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(5, 10, 2), Vector3.down, out var hit, 20));
            var el = hit.collider.GetComponentInParent<LayoutElement>();
            Assert.AreEqual(LayoutElementKind.Road, el.Kind);
            Assert.AreEqual(id, el.Id);
        }

        [Test]
        public void RoadsRebuildOnlyWhenTheyChange()
        {
            var a = H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6)).RoadId;
            var b = H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(10, 10), 6)).RoadId;
            var (first, second) = (view.GetInstance(a), view.GetInstance(b));
            H.Execute(new PlaceObject("sofa", new Vector2(2, 2)));
            Assert.AreSame(first, view.GetInstance(a));
            Assert.AreSame(second, view.GetInstance(b));

            H.Execute(new MoveNode(H.Layout.GetRoad(b).End.Id, new Vector2(10, 12)));
            Assert.AreSame(first, view.GetInstance(a));
            Assert.AreNotSame(second, view.GetInstance(b));

            H.Execute(new RemoveRoad(b));
            Assert.IsNull(view.GetInstance(b));
            Assert.AreEqual(1, Elements(LayoutElementKind.Road).Length);
            H.Undo();
            Assert.AreEqual(2, Elements(LayoutElementKind.Road).Length);
        }

        [Test]
        public void ACurvedRoadsMeshAndColliderFollowTheCurve()
        {
            var a = H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6)).RoadId;
            var straight = view.GetInstance(a);
            H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(10, 10), 6, smooth: true));
            Assert.AreNotSame(straight, view.GetInstance(a), "a handle change rebuilds the road");
            var road = H.Layout.GetRoad(a);
            Vector2 mid = road.PointAt(0.5f), left = Vector2.Perpendicular(road.TangentAt(0.5f).normalized);
            Assert.Greater(Vector2.Distance(mid, new Vector2(5, 0)), 0.5f, "the road bends");

            Physics.SyncTransforms();
            bool Hits(Vector2 p) => Physics.Raycast(new Vector3(p.x, 10, p.y), Vector3.down, out var hit, 20) && hit.collider.GetComponentInParent<LayoutElement>().Id == a;
            Assert.IsTrue(Hits(mid + left * 2.8f));
            Assert.IsTrue(Hits(mid - left * 2.8f));
            Assert.IsFalse(Hits(mid + left * 3.3f));
            Assert.IsFalse(Hits(mid - left * 3.3f));
            var bounds = view.GetInstance(a).GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.Less(bounds.min.z, -3.5f, "the mesh follows the bend");
        }

        // Every point on every road's surface, sampled along it and across it, is covered by exactly one road or junction collider.
        void AssertCoveredOnce()
        {
            Physics.SyncTransforms();
            foreach (var r in H.Layout.Roads)
                for (int k = 0; k < 40; k++)
                {
                    float u = (k + 0.37f) / 40;
                    Vector2 p = r.PointAt(u), left = Vector2.Perpendicular(r.TangentAt(u).normalized);
                    foreach (float x in new[] { -0.9f, -0.45f, 0, 0.45f, 0.9f })
                    {
                        var q = p + left * x * r.Width / 2;
                        var hits = Physics.RaycastAll(new Vector3(q.x, 10, q.y), Vector3.down, 20)
                            .Select(h => h.collider.GetComponentInParent<LayoutElement>()).Where(e => e && e.Kind is LayoutElementKind.Road or LayoutElementKind.Junction).ToList();
                        Assert.AreEqual(1, hits.Count, $"{r.Id} at {u:0.00}, {x}: {string.Join(", ", hits.Select(e => e.Id))}");
                    }
                }
        }

        [Test]
        public void ATJunctionIsOneSurfaceWithNoGapsOrOverlaps()
        {
            H.Execute(new AddRoad(Vector2.zero, new Vector2(20, 0), 6));
            H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(10, 10), 4));
            var node = H.Layout.FindNode(new Vector2(10, 0), Layout.Epsilon);
            var junction = Elements(LayoutElementKind.Junction).Single();
            Assert.AreEqual(node.Id, junction.Id);
            Assert.AreSame(junction.gameObject, view.GetInstance(node.Id));
            Assert.AreEqual(1, junction.GetComponents<Collider>().Length);
            Assert.AreEqual(1, junction.GetComponent<MeshRenderer>().sharedMaterials.Length, "no markings on a junction");
            AssertCoveredOnce();
        }

        [Test]
        public void AnXJunctionIsOneSurfaceWithNoGapsOrOverlaps()
        {
            H.Execute(new AddRoad(Vector2.zero, new Vector2(20, 0), 6));
            H.Execute(new AddRoad(new Vector2(10, -10), new Vector2(10, 0), 6));
            H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(10, 10), 6));
            Assert.AreEqual(1, Elements(LayoutElementKind.Junction).Length);
            AssertCoveredOnce();
        }

        [Test]
        public void AJunctionOnACurvedRoadHasNoGapsOrOverlaps()
        {
            H.Execute(new AddRoad(Vector2.zero, new Vector2(20, 0), 6));
            H.Execute(new AddRoad(new Vector2(20, 0), new Vector2(30, 20), 6, smooth: true));
            var at = H.Layout.Roads[0].PointAt(0.6f);
            H.Execute(new AddRoad(at, at + new Vector2(-4, -12), 6));
            Assert.AreEqual(1, Elements(LayoutElementKind.Junction).Length);
            AssertCoveredOnce();
        }

        [Test]
        public void ASharpCornerIsFilledWithoutOverlaps()
        {
            H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6));
            H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(10, 10), 6));
            Assert.AreEqual(1, Elements(LayoutElementKind.Junction).Length);
            AssertCoveredOnce();
        }

        [Test]
        public void RoadsRunningSmoothlyThroughANodeNeedNoJunction()
        {
            H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6));
            H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(20, 5), 6, smooth: true));
            H.Execute(new AddRoad(new Vector2(30, 0), new Vector2(40, 0), 6));
            H.Execute(new AddRoad(new Vector2(40, 0), new Vector2(50, 0), 6));
            Assert.IsEmpty(Elements(LayoutElementKind.Junction));
            AssertCoveredOnce();
        }

        [Test]
        public void AJunctionGoesWhenItsBranchIsRemovedAndComesBackOnUndo()
        {
            H.Execute(new AddRoad(Vector2.zero, new Vector2(20, 0), 6));
            var branch = H.Execute(new AddRoad(new Vector2(10, 0), new Vector2(10, 10), 6)).RoadId;
            H.Execute(new RemoveRoad(branch));
            Assert.IsEmpty(Elements(LayoutElementKind.Junction));
            AssertCoveredOnce();
            H.Undo();
            Assert.AreEqual(1, Elements(LayoutElementKind.Junction).Length);
            AssertCoveredOnce();
        }

        [Test]
        public void RoadsUseTheirStylesMaterials()
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var style = ScriptableObject.CreateInstance<RoadStyle>();
            try
            {
                var basis = probe.GetComponent<Renderer>().sharedMaterial;
                style.id = "tarmac";
                (style.surface, style.markings, style.kerbs) = (new Material(basis), new Material(basis), new Material(basis));
                view.RoadStyles.Add(style);
                var id = H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6, "tarmac")).RoadId;
                CollectionAssert.AreEqual(new[] { style.surface, style.markings, style.kerbs }, view.GetInstance(id).GetComponent<MeshRenderer>().sharedMaterials);
                Assert.Throws<LayoutException>(() => H.Execute(new AddRoad(new Vector2(0, 20), new Vector2(10, 20), 6, "gravel")));
            }
            finally
            {
                Object.DestroyImmediate(probe);
                Object.DestroyImmediate(style.surface);
                Object.DestroyImmediate(style.markings);
                Object.DestroyImmediate(style.kerbs);
                Object.DestroyImmediate(style);
            }
        }

        [Test]
        public void ARoadsColliderGripsWithItsStylesPhysicsMaterial()
        {
            var style = ScriptableObject.CreateInstance<RoadStyle>();
            style.id = "tarmac";
            style.physicsMaterial = new PhysicsMaterial { dynamicFriction = 0.9f };
            try
            {
                view.RoadStyles.Add(style);
                var tarmac = H.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6, "tarmac")).RoadId;
                var plain = H.Execute(new AddRoad(new Vector2(0, 20), new Vector2(10, 20), 6)).RoadId;
                var collider = view.GetInstance(tarmac).GetComponent<Collider>();
                Assert.AreSame(style.physicsMaterial, collider.sharedMaterial);
                Assert.AreEqual(0.9f, Vehicle.GripOf(collider));
                Assert.AreEqual(Vehicle.DefaultGrip, Vehicle.GripOf(view.GetInstance(plain).GetComponent<Collider>()));
            }
            finally
            {
                Object.DestroyImmediate(style.physicsMaterial);
                Object.DestroyImmediate(style);
            }
        }

        [Test]
        public void LoadRefusesAnUnknownRoadStyle()
        {
            var h = new LayoutHistory();
            h.Execute(new AddRoad(Vector2.zero, new Vector2(10, 0), 6, "gravel"));
            Assert.Throws<LayoutException>(() => view.Load(LayoutJson.ToJson(h.Layout)));
            Assert.IsEmpty(view.Layout.Roads);
        }

        [Test]
        public void AClosedTrackShowsItsStartLineAndDirectionWithoutACollider()
        {
            var corners = new Vector2[] { new(0, 0), new(20, 0), new(20, 20), new(0, 20) };
            var roads = Enumerable.Range(0, 4).Select(i => H.Execute(new AddRoad(corners[i], corners[(i + 1) % 4], 6)).RoadId).ToArray();
            var id = H.Execute(new AddTrack("Oval", roads)).TrackId;
            H.Execute(new MoveStartLine(id, new Vector2(10, 0)));
            var track = Elements(LayoutElementKind.Track).Single();
            Assert.AreEqual(id, track.Id);
            Assert.AreSame(track.gameObject, view.GetInstance(id));
            Assert.IsNull(track.GetComponent<Collider>());
            var bounds = track.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(9.7f, bounds.min.x, 1e-3, "the start line across the road at x = 10");
            Assert.AreEqual(6f, bounds.size.z, 1e-3);
            Assert.AreEqual(13.8f, bounds.max.x, 1e-3, "the arrow's tip, ahead in the direction of travel");

            H.Execute(new RemoveRoad(roads[2]));
            Assert.IsEmpty(Elements(LayoutElementKind.Track), "an open track shows nothing");
            H.Undo();
            Assert.AreEqual(id, Elements(LayoutElementKind.Track).Single().Id);
        }

        [Test]
        public void RoadHeightMovesRoadsJunctionsAndTracksTogether()
        {
            var corners = new Vector2[] { new(0, 0), new(20, 0), new(20, 20), new(0, 20) };
            var roads = Enumerable.Range(0, 4).Select(i => H.Execute(new AddRoad(corners[i], corners[(i + 1) % 4], 6)).RoadId).ToArray();
            var track = H.Execute(new AddTrack("Oval", roads)).TrackId;
            var corner = H.Layout.FindNode(new Vector2(20, 0), Layout.Epsilon).Id;
            Assert.AreEqual(0.02f, view.RoadHeight);

            view.RoadHeight = -0.065f;
            Bounds Of(string id) => view.GetInstance(id).GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.AreEqual(-0.065f, Of(roads[0]).min.y, 1e-5, "surface");
            Assert.AreEqual(-0.06f, Of(roads[0]).max.y, 1e-5, "markings and kerbs one step above");
            Assert.AreEqual(-0.065f, Of(corner).center.y, 1e-5, "junction");
            Assert.AreEqual(-0.055f, Of(track).center.y, 1e-5, "start line above the markings");

            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(10, 10, 2), Vector3.down, out var hit, 20));
            Assert.AreEqual(-0.065f, hit.point.y, 1e-4, "road collider");
            Assert.IsTrue(Physics.Raycast(new Vector3(20, 10, 0), Vector3.down, out hit, 20));
            Assert.AreEqual(LayoutElementKind.Junction, hit.collider.GetComponentInParent<LayoutElement>().Kind);
            Assert.AreEqual(-0.065f, hit.point.y, 1e-4, "junction collider");
        }
    }
}
