using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class LayoutCommandJsonTests
    {
        // One of every command, recorded through Executed.
        static (LayoutHistory history, List<LayoutCommand> log) EveryCommand()
        {
            var h = new LayoutHistory();
            var log = new List<LayoutCommand>();
            h.Executed += log.Add;
            var w1 = h.Execute(new AddWall(Vector2.zero, new Vector2(6, 0), 0.2f, 2.7f, "brick")).WallId;
            var w2 = h.Execute(new AddWall(new Vector2(6, 0), new Vector2(6, 4), 0.2f, 2.7f)).WallId;
            h.Execute(new MoveNode(h.Layout.GetWall(w2).End.Id, new Vector2(6, 5), connect: false));
            h.Execute(new MoveWall(w2, new Vector2(0.5f, 0)));
            h.Execute(new SetWall(w1, 0.25f, 3f));
            var door = h.Execute(new AddOpening(w1, OpeningKind.Door, new OpeningShape { Offset = 1, Width = 0.9f, Height = 2.1f, HingeAtEnd = true, SwingFlipped = true })).OpeningId;
            var window = h.Execute(new AddOpening(w1, OpeningKind.Window, new OpeningShape { Offset = 3, Width = 1.2f, Height = 1.1f, Sill = 0.9f })).OpeningId;
            h.Execute(new SetOpening(window, new OpeningShape { Offset = 3.5f, Width = 1.2f, Height = 1.1f, Sill = 0.8f }));
            h.Execute(new RemoveOpening(door));
            var sofa = h.Execute(new PlaceObject("sofa", new Vector2(2, 2), 90, new Vector3(1.2f, 1, 0.8f), 0.3f)).ObjectId;
            h.Execute(new SetObjectTransform(sofa, new Vector2(3, 2), 45, Vector3.one * 1.1f, 0.5f));
            h.Execute(new SetData(sofa, "owner", "ada"));
            h.Execute(new SetData(w1, "paint", "sage"));
            h.Execute(new SetData(w1, "paint", null));
            h.Execute(new RemoveObject(h.Execute(new PlaceObject("lamp", Vector2.one)).ObjectId));
            h.Execute(new RemoveWall(h.Execute(new AddWall(new Vector2(10, 0), new Vector2(12, 0), 0.2f, 2.7f)).WallId));
            var lone = h.Execute(new AddWall(new Vector2(20, 0), new Vector2(22, 0), 0.2f, 2.7f)).WallId;
            h.Execute(new RemoveNode(h.Layout.GetWall(lone).Start.Id));
            var road = h.Execute(new AddRoad(new Vector2(0, 10), new Vector2(8, 10), 6, "tarmac")).RoadId;
            h.Execute(new AddRoad(new Vector2(8, 10), new Vector2(8, 20), 4));
            h.Execute(new RemoveRoad(h.Execute(new AddRoad(new Vector2(30, 0), new Vector2(40, 0), 6)).RoadId));
            h.Execute(new MoveNode(h.Layout.GetRoad(road).Start.Id, new Vector2(-2, 10)));
            var curve = h.Execute(new AddRoad(new Vector2(8, 20), new Vector2(20, 24), 4, smooth: true)).RoadId;
            h.Execute(new SetRoadHandle(curve, h.Layout.GetRoad(curve).Start.Id, new Vector2(3, 1), broken: true));
            return (h, log);
        }

        [Test]
        public void ReplayingASavedLogRebuildsTheSameLayoutWithTheSameIds()
        {
            var (original, log) = EveryCommand();
            var json = LayoutCommandJson.ToJson(log);
            var replay = new LayoutHistory();
            foreach (var c in LayoutCommandJson.FromJsonList(json)) replay.Execute(c);
            Assert.AreEqual(LayoutTests.Describe(original.Layout), LayoutTests.Describe(replay.Layout));
        }

        [Test]
        public void EveryCommandRoundTripsOnItsOwn()
        {
            var (original, log) = EveryCommand();
            var replay = new LayoutHistory();
            foreach (var c in log) replay.Execute(LayoutCommandJson.FromJson(LayoutCommandJson.ToJson(c)));
            Assert.AreEqual(LayoutTests.Describe(original.Layout), LayoutTests.Describe(replay.Layout));
        }

        [Test]
        public void ExecutedReportsOnlyRecordedEdits()
        {
            var h = new LayoutHistory();
            var seen = new List<LayoutCommand>();
            h.Executed += seen.Add;
            var w = h.Execute(new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f));
            h.Preview(new MoveNode(h.Layout.GetWall(w.WallId).End.Id, new Vector2(5, 0), connect: false));
            h.CancelPreview();
            h.Undo();
            h.Redo();
            Assert.Throws<LayoutException>(() => h.Execute(new RemoveWall("wall-404")));
            CollectionAssert.AreEqual(new LayoutCommand[] { w }, seen);
        }

        [Test]
        public void SavedCommandsAreVersioned()
        {
            StringAssert.Contains("\"version\":1", LayoutCommandJson.ToJson(new RemoveWall("wall-1")));
        }

        [Test]
        public void UnknownCommandsAndVersionsAreRefused()
        {
            var e = Assert.Throws<LayoutException>(() => LayoutCommandJson.FromJson("{\"version\":1,\"type\":\"paintWall\"}"));
            StringAssert.Contains("paintWall", e.Message);
            Assert.Throws<LayoutException>(() => LayoutCommandJson.FromJson("{\"version\":9,\"type\":\"removeWall\"}"));
            Assert.Throws<LayoutException>(() => LayoutCommandJson.FromJson("{ not json"));
        }
    }
}
