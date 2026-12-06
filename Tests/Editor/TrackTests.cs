using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class TrackTests
    {
        LayoutHistory h;
        Layout L => h.Layout;
        string[] roads;

        // A 20 x 20 square of four straight roads, 6 m wide, each drawn anticlockwise from (0, 0).
        [SetUp]
        public void SetUp()
        {
            h = new LayoutHistory();
            var corners = new Vector2[] { new(0, 0), new(20, 0), new(20, 20), new(0, 20) };
            roads = Enumerable.Range(0, 4).Select(i => h.Execute(new AddRoad(corners[i], corners[(i + 1) % 4], 6)).RoadId).ToArray();
        }

        string Track(params string[] route) => h.Execute(new AddTrack("Oval", route)).TrackId;

        string Refusal(LayoutCommand c)
        {
            var before = LayoutTests.Describe(L);
            var message = Assert.Throws<LayoutException>(() => h.Execute(c)).Message;
            Assert.AreEqual(before, LayoutTests.Describe(L), "a refused edit changes nothing");
            return message;
        }

        static void AreEqual(Vector2 expected, Vector2 actual) => Assert.Less(Vector2.Distance(expected, actual), 1e-3f, $"expected {expected}, got {actual}");

        float Along(string track, float x, float y) => L.DistanceAlong(L.GetTrack(track), new Vector2(x, y)) ?? float.NaN;

        [Test]
        public void ARouteThatClosesALoopMakesATrack()
        {
            var id = Track(roads);
            var t = L.GetTrack(id);
            Assert.AreEqual("Oval", t.Name);
            CollectionAssert.AreEqual(roads, t.Route);
            Assert.AreEqual(0, t.StartLine);
            Assert.AreEqual(80, L.LapLength(t).Value, 1e-3f);
            Assert.IsTrue(L.Loop(t).All(l => l.forward));
        }

        [Test]
        public void ARouteMustCloseALoopInDrivingOrder()
        {
            StringAssert.Contains("loop", Refusal(new AddTrack("Oval", roads.Take(3))));
            StringAssert.Contains("loop", Refusal(new AddTrack("Oval", new[] { roads[0], roads[2], roads[1], roads[3] })));
            StringAssert.Contains("loop", Refusal(new AddTrack("Oval", new string[0])));
            StringAssert.Contains("twice", Refusal(new AddTrack("Oval", roads.Append(roads[0]))));
            StringAssert.Contains("road-99", Refusal(new AddTrack("Oval", roads.Append("road-99"))));
            Assert.IsEmpty(L.Tracks);
        }

        [Test]
        public void DirectionOfTravelFollowsTheRoutesOrder()
        {
            var forward = Track(roads);
            var backward = h.Execute(new AddTrack("Reverse", roads.Reverse())).TrackId;
            Assert.IsTrue(L.Loop(L.GetTrack(backward)).All(l => !l.forward));
            Assert.AreEqual(5, Along(forward, 5, 0), 1e-3f);
            Assert.AreEqual(75, Along(backward, 5, 0), 1e-3f, "starts at (0, 0) up the left side, so (5, 0) comes last");
            AreEqual(new Vector2(0, 1), L.PointAlong(L.GetTrack(backward), 0).Value.forward);
        }

        [Test]
        public void NamesFollowTheRoomRules()
        {
            StringAssert.Contains("name", Refusal(new AddTrack(" ", roads)));
            StringAssert.Contains("32", Refusal(new AddTrack(new string('a', 33), roads)));
            var id = Track(roads);
            StringAssert.Contains("already", Refusal(new AddTrack("OVAL", roads)));
            var other = h.Execute(new AddTrack("Ring", roads)).TrackId;
            StringAssert.Contains("already", Refusal(new RenameTrack(other, "oval")));
            h.Execute(new RenameTrack(id, "OVAL"));
            Assert.AreEqual("OVAL", L.GetTrack(id).Name);
        }

        [Test]
        public void TheStartLineMovesToTheNearestPointOnTheRoute()
        {
            var id = Track(roads);
            h.Execute(new MoveStartLine(id, new Vector2(22, 5)));
            var t = L.GetTrack(id);
            Assert.AreEqual(25, t.StartLine, 1e-3f);
            var start = L.PointAlong(t, 0).Value;
            Assert.AreEqual(roads[1], start.road.Id);
            AreEqual(new Vector2(20, 5), start.point);
            AreEqual(new Vector2(0, 1), start.forward);
            AreEqual(new Vector2(15, 20), L.PointAlong(t, 20).Value.point);
            AreEqual(new Vector2(20, 4), L.PointAlong(t, -1).Value.point);
            StringAssert.Contains("road", Refusal(new MoveStartLine(id, new Vector2(10, 10))));
        }

        [Test]
        public void DistanceAlongRunsFromTheStartLineAndWrapsAtTheLap()
        {
            var id = Track(roads);
            h.Execute(new MoveStartLine(id, new Vector2(20, 5)));
            Assert.AreEqual(0, Along(id, 20, 5), 1e-3f);
            Assert.AreEqual(5, Along(id, 18, 10), 1e-3f, "anywhere across the road");
            Assert.AreEqual(55, Along(id, 0, 0), 1e-3f);
            Assert.AreEqual(65, Along(id, 10, -2.9f), 1e-3f);
            Assert.AreEqual(79, Along(id, 20, 4), 1e-3f);
            Assert.IsNull(L.DistanceAlong(L.GetTrack(id), new Vector2(10, -4)), "off the road");
            Assert.AreEqual(65, L.DistanceAlong(L.GetTrack(id), new Vector2(10, -4), margin: 1.5f).Value, 1e-3f);
            Assert.IsNull(L.DistanceAlong(L.GetTrack(id), new Vector2(10, 10)));
        }

        [Test]
        public void DistancesFollowCurvedRoads()
        {
            h = new LayoutHistory();
            var a = h.Execute(new AddRoad(new Vector2(0, 0), new Vector2(30, 0), 6)).RoadId;
            var b = h.Execute(new AddRoad(new Vector2(30, 0), new Vector2(15, 25), 6)).RoadId;
            var c = h.Execute(new AddRoad(new Vector2(15, 25), new Vector2(0, 0), 6)).RoadId;
            h.Execute(new SetRoadHandle(a, L.GetRoad(a).Start.Id, new Vector2(10, -8), broken: true));
            var road = L.GetRoad(a);
            Assert.AreEqual(road.Length, road.LengthTo(1), 1e-4f);
            Assert.AreEqual(0.3f, road.TAt(road.LengthTo(0.3f)), 1e-3f);
            var t = L.GetTrack(h.Execute(new AddTrack("Bend", new[] { a, b, c })).TrackId);
            Assert.AreEqual(road.Length + L.GetRoad(b).Length + L.GetRoad(c).Length, L.LapLength(t).Value, 1e-3f);
            Assert.AreEqual(road.LengthTo(0.4f), L.DistanceAlong(t, road.PointAt(0.4f)).Value, 1e-2f);
            AreEqual(road.PointAt(0.4f), L.PointAlong(t, road.LengthTo(0.4f)).Value.point);
        }

        [Test]
        public void SplittingARoadInTheRoutePutsBothHalvesInItsPlace()
        {
            var id = Track(roads);
            var back = h.Execute(new AddTrack("Reverse", roads.Reverse())).TrackId;
            h.Execute(new MoveStartLine(id, new Vector2(12, 0)));
            h.Execute(new MoveStartLine(back, new Vector2(4, 0)));
            h.Execute(new AddRoad(new Vector2(10, -10), new Vector2(10, 0), 6));
            var half = L.Roads.Single(r => r.Start.Position == new Vector2(10, 0) && r.End.Position == new Vector2(20, 0)).Id;

            var t = L.GetTrack(id);
            CollectionAssert.AreEqual(new[] { roads[0], half, roads[1], roads[2], roads[3] }, t.Route);
            Assert.AreEqual(80, L.LapLength(t).Value, 1e-3f);
            AreEqual(new Vector2(12, 0), L.PointAlong(t, 0).Value.point);
            Assert.AreEqual(3, Along(id, 15, 0), 1e-3f);

            var r = L.GetTrack(back);
            CollectionAssert.AreEqual(new[] { roads[3], roads[2], roads[1], half, roads[0] }, r.Route);
            Assert.IsNotNull(L.Loop(r));
            AreEqual(new Vector2(4, 0), L.PointAlong(r, 0).Value.point);
        }

        [Test]
        public void SplittingTheFirstRoadLeavesTheStartLineInPlace()
        {
            var id = h.Execute(new AddTrack("Reverse", roads.Reverse())).TrackId;
            h.Execute(new MoveStartLine(id, new Vector2(0, 15)));
            h.Execute(new AddRoad(new Vector2(-10, 10), new Vector2(0, 10), 6));
            var t = L.GetTrack(id);
            Assert.AreEqual(5, t.Route.Count);
            Assert.AreEqual(roads[3], t.Route[1], "driven backward, so the far half comes first");
            AreEqual(new Vector2(0, 15), L.PointAlong(t, 0).Value.point);
        }

        [Test]
        public void MovingANodeOntoARouteRoadSplitsItIntoTheRoute()
        {
            var id = Track(roads);
            var spur = h.Execute(new AddRoad(new Vector2(30, 10), new Vector2(40, 10), 6)).RoadId;
            h.Execute(new MoveNode(L.GetRoad(spur).Start.Id, new Vector2(20, 10)));
            var t = L.GetTrack(id);
            Assert.AreEqual(5, t.Route.Count);
            Assert.AreEqual(roads[1], t.Route[1]);
            Assert.IsNotNull(L.Loop(t));
            Assert.AreEqual(30, Along(id, 20, 10), 1e-3f);
        }

        [Test]
        public void RemovingARouteRoadLeavesTheTrackOpenAndUndoClosesIt()
        {
            var id = Track(roads);
            h.Execute(new RemoveRoad(roads[2]));
            var t = L.GetTrack(id);
            CollectionAssert.AreEqual(roads, t.Route, "the route keeps the removed road");
            Assert.IsNull(L.Loop(t));
            Assert.IsNull(L.LapLength(t));
            Assert.IsNull(L.DistanceAlong(t, new Vector2(5, 0)));
            Assert.IsNull(L.PointAlong(t, 0));
            StringAssert.Contains("open", Refusal(new MoveStartLine(id, new Vector2(5, 0))));
            h.Undo();
            Assert.IsNotNull(L.Loop(L.GetTrack(id)));
        }

        [Test]
        public void ReroutingFollowsTheRouteRulesAndKeepsTheStartLineOnTheNewRoute()
        {
            var id = Track(roads);
            h.Execute(new MoveStartLine(id, new Vector2(5, 0)));
            StringAssert.Contains("loop", Refusal(new RerouteTrack(id, roads.Take(2))));
            h.Execute(new RerouteTrack(id, new[] { roads[2], roads[3], roads[0], roads[1] }));
            var t = L.GetTrack(id);
            Assert.AreEqual(45, t.StartLine, 1e-3f);
            AreEqual(new Vector2(5, 0), L.PointAlong(t, 0).Value.point);

            h.Execute(new RemoveRoad(roads[0]));
            var detour = h.Execute(new AddRoad(new Vector2(0, 0), new Vector2(20, 0), 6)).RoadId;
            h.Execute(new RerouteTrack(id, new[] { detour, roads[1], roads[2], roads[3] }));
            Assert.AreEqual(0, L.GetTrack(id).StartLine, "an open track's start line goes to the start of the route");
            Assert.IsNotNull(L.Loop(L.GetTrack(id)));
        }

        [Test]
        public void TrackEditsUndoAndRedo()
        {
            var id = Track(roads);
            h.Execute(new RenameTrack(id, "Ring"));
            h.Execute(new MoveStartLine(id, new Vector2(20, 5)));
            h.Execute(new RerouteTrack(id, roads.Reverse()));
            h.Execute(new RemoveTrack(id));
            Assert.IsEmpty(L.Tracks);
            Assert.AreEqual(4, L.Roads.Count, "its roads stay");
            h.Undo();
            var t = L.GetTrack(id);
            CollectionAssert.AreEqual(roads.Reverse(), t.Route);
            Assert.AreEqual(55, t.StartLine, 1e-3f);
            h.Undo();
            Assert.AreEqual(25, L.GetTrack(id).StartLine, 1e-3f);
            h.Undo(); h.Undo();
            Assert.AreEqual("Oval", L.GetTrack(id).Name);
            h.Undo();
            Assert.IsEmpty(L.Tracks);
            h.Redo(); h.Redo();
            Assert.AreEqual("Ring", L.GetTrack(id).Name);
        }

        [Test]
        public void AGameRuleCanRefuseATrack()
        {
            h.Rules.Add((c, before, after) => c is AddTrack && after.Tracks.Count > 1 ? "One track only" : null);
            Track(roads);
            Assert.AreEqual("One track only", Refusal(new AddTrack("Ring", roads)));
        }

        [Test]
        public void TracksRoundTripThroughJson()
        {
            var id = Track(roads);
            h.Execute(new MoveStartLine(id, new Vector2(20, 5)));
            var open = h.Execute(new AddTrack("Ring", roads.Reverse())).TrackId;
            h.Execute(new RemoveRoad(roads[2]));
            var json = LayoutJson.ToJson(L);
            StringAssert.Contains($"\"version\": {LayoutJson.Version}", json);
            Assert.AreEqual(7, LayoutJson.Version);
            var loaded = LayoutJson.FromJson(json);
            Assert.AreEqual(LayoutTests.Describe(L), LayoutTests.Describe(loaded));
            Assert.IsNull(loaded.Loop(loaded.GetTrack(open)), "an open track loads open");
            Assert.AreEqual(25, loaded.GetTrack(id).StartLine, 1e-3f);
        }

        [Test]
        public void ANewIdNeverReusesARemovedRouteRoadsId()
        {
            var id = Track(roads);
            h.Execute(new RemoveRoad(roads[3]));
            var last = h.Execute(new AddRoad(new Vector2(0, 20), new Vector2(0, 0), 6)).RoadId;
            h.Execute(new RerouteTrack(id, roads.Take(3).Append(last)));
            h.Execute(new RemoveRoad(last));
            var json = LayoutJson.ToJson(L).Replace($"\"nextId\": {L.nextId}", "\"nextId\": 0");
            var loaded = new LayoutHistory(LayoutJson.FromJson(json));
            var road = loaded.Execute(new AddRoad(new Vector2(0, 20), new Vector2(0, 0), 6)).RoadId;
            Assert.AreNotEqual(last, road);
            Assert.IsNull(loaded.Layout.Loop(loaded.Layout.GetTrack(id)));
        }

        [Test]
        public void LayoutsWithoutTracksStillLoad()
        {
            var json = LayoutJson.ToJson(L).Replace($"\"version\": {LayoutJson.Version}", "\"version\": 6");
            json = System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"tracks\": \\[\\s*\\]", "");
            StringAssert.DoesNotContain("tracks", json);
            var loaded = LayoutJson.FromJson(json);
            Assert.IsEmpty(loaded.Tracks);
            Assert.AreEqual(4, loaded.Roads.Count);
        }

        [Test]
        public void ATrackFileWithATakenNameIsRefused()
        {
            Track(roads);
            var dup = LayoutJson.ToJson(L).Replace("\"tracks\": [", "\"tracks\": [{\"id\": \"track-99\", \"name\": \"oval\", \"route\": [], \"startLine\": 0},");
            StringAssert.Contains("already", Assert.Throws<LayoutException>(() => LayoutJson.FromJson(dup)).Message);
        }

        [Test]
        public void TrackCommandsRoundTripThroughJson()
        {
            LayoutCommand[] commands =
            {
                new AddTrack("Oval", roads), new RenameTrack("track-9", "Ring"), new RerouteTrack("track-9", roads.Reverse()),
                new MoveStartLine("track-9", new Vector2(20, 5)), new RemoveTrack("track-9"),
            };
            var back = LayoutCommandJson.FromJsonList(LayoutCommandJson.ToJson(commands));
            Assert.AreEqual("Oval", ((AddTrack)back[0]).Name);
            CollectionAssert.AreEqual(roads, ((AddTrack)back[0]).Route);
            Assert.AreEqual("Ring", ((RenameTrack)back[1]).Name);
            CollectionAssert.AreEqual(roads.Reverse(), ((RerouteTrack)back[2]).Route);
            Assert.AreEqual(new Vector2(20, 5), ((MoveStartLine)back[3]).Position);
            Assert.AreEqual("track-9", ((RemoveTrack)back[4]).TrackId);

            var replay = new LayoutHistory(h.Start);
            foreach (var c in LayoutCommandJson.FromJsonList(LayoutCommandJson.ToJson(h.Applied.Append(new AddTrack("Oval", roads))))) replay.Execute(c);
            Assert.AreEqual(1, replay.Layout.Tracks.Count);
        }
    }
}
