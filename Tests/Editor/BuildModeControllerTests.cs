using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class BuildModeControllerTests
    {
        GameObject root;
        BuildModeController controller;
        LayoutHistory H => controller.View.History;
        string room;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Layout");
            root.SetActive(false);
            var view = root.AddComponent<LayoutView>();
            controller = root.AddComponent<BuildModeController>();
            controller.View = view;
            var corners = new Vector2[] { new(0, 0), new(4, 0), new(4, 4), new(0, 4) };
            var first = "";
            for (int i = 0; i < 4; i++)
            {
                var id = H.Execute(new AddWall(corners[i], corners[(i + 1) % 4], 0.2f, 2.7f)).WallId;
                if (i == 0) first = id;
            }
            H.Execute(new AddOpening(first, OpeningKind.Door, new OpeningShape { Offset = 1, Width = 1, Height = 2.1f }));
            room = H.Execute(new AddRoom("Kitchen", new Vector2(2, 2))).RoomId;
            controller.Select(new Selection(SelectionKind.Room, room));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void ARoomIsRemovedAtOnceWithoutAConfirmHook()
        {
            controller.DeleteSelection();
            Assert.IsEmpty(H.Layout.Rooms);
            Assert.IsTrue(controller.Selection.IsNone);
        }

        [Test]
        public void AHostCanConfirmARoomRemovalLater()
        {
            string asked = null;
            System.Action remove = null;
            controller.ConfirmRemoveRoom = (id, doRemove) => { asked = id; remove = doRemove; return true; };
            controller.DeleteSelection();
            Assert.AreEqual(room, asked);
            Assert.AreEqual(1, H.Layout.Rooms.Count, "kept until confirmed");

            remove();
            Assert.IsEmpty(H.Layout.Rooms);
            Assert.IsTrue(controller.Selection.IsNone);
        }

        [Test]
        public void AHostThatDeclinesToTakeOverLetsTheRemovalHappen()
        {
            controller.ConfirmRemoveRoom = (_, _) => false;
            controller.DeleteSelection();
            Assert.IsEmpty(H.Layout.Rooms);
        }

        [Test]
        public void OtherDeletionsDontAsk()
        {
            controller.ConfirmRemoveRoom = (_, _) => { Assert.Fail("asked"); return true; };
            var wall = H.Layout.Walls[1].Id;
            controller.Select(new Selection(SelectionKind.Wall, wall));
            controller.DeleteSelection();
            Assert.AreEqual(3, H.Layout.Walls.Count);
        }

        [Test]
        public void ASelectedRoadIsDeleted()
        {
            var road = H.Execute(new AddRoad(new Vector2(0, 10), new Vector2(10, 10), 6)).RoadId;
            controller.Select(new Selection(SelectionKind.Road, road));
            controller.DeleteSelection();
            Assert.IsEmpty(H.Layout.Roads);
            Assert.IsTrue(controller.Selection.IsNone);
        }

        [Test]
        public void TheTrackToolPicksARouteInDrivingOrderNamesItAndMovesItsStartLine()
        {
            var corners = new Vector2[] { new(20, 0), new(40, 0), new(40, 20), new(20, 20) };
            var roads = Enumerable.Range(0, 4).Select(i => H.Execute(new AddRoad(corners[i], corners[(i + 1) % 4], 6)).RoadId).ToArray();
            controller.SetTool(BuildTool.Track);
            void Click(float x, float y) => controller.TrackTool(new Vector2(x, y), down: true, overUI: false);

            Click(30, 1); Click(41, 10); Click(30, 21); Click(30, 21);
            CollectionAssert.AreEqual(roads.Take(2), controller.PendingRoute, "clicking the last road again drops it");
            Assert.IsFalse(controller.CreateTrack("Oval"));
            StringAssert.Contains("loop", controller.Message);
            Click(30, 21); Click(19, 10);
            Assert.IsTrue(controller.CreateTrack("Oval"));
            var id = H.Layout.Tracks.Single().Id;
            CollectionAssert.AreEqual(roads, H.Layout.GetTrack(id).Route);
            Assert.AreEqual(new Selection(SelectionKind.Track, id), controller.Selection);
            Assert.IsEmpty(controller.PendingRoute);

            Click(40, 5);
            Assert.AreEqual(25, H.Layout.GetTrack(id).StartLine, 1e-3f);
            Assert.IsTrue(controller.RenameSelectedTrack("Ring"));
            Assert.AreEqual("Ring", H.Layout.GetTrack(id).Name);

            controller.Select(Selection.None);
            Click(40.5f, 5.5f);
            Assert.AreEqual(new Selection(SelectionKind.Track, id), controller.Selection, "clicking near its start line selects it");
            controller.DeleteSelection();
            Assert.IsEmpty(H.Layout.Tracks);
            Assert.AreEqual(4, H.Layout.Roads.Count);
        }

        [Test]
        public void TheTrackToolCanBeTurnedOff()
        {
            controller.tracks = false;
            controller.SetTool(BuildTool.Track);
            Assert.AreNotEqual(BuildTool.Track, controller.Tool);
        }

        [Test]
        public void TheRoadToolCanBeTurnedOff()
        {
            controller.roads = false;
            controller.SetTool(BuildTool.Road);
            Assert.AreNotEqual(BuildTool.Road, controller.Tool);
        }
    }
}
