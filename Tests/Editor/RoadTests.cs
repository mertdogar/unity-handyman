using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class RoadTests
    {
        LayoutHistory h;
        Layout L => h.Layout;

        [SetUp]
        public void SetUp() => h = new LayoutHistory();

        string Road(float x0, float y0, float x1, float y1, float width = 6, string style = null, bool smooth = false) =>
            h.Execute(new AddRoad(new Vector2(x0, y0), new Vector2(x1, y1), width, style, smooth)).RoadId;

        Node NodeAt(float x, float y) => L.FindNode(new Vector2(x, y), Layout.Epsilon);

        static void AreEqual(Vector2 expected, Vector2 actual) => Assert.Less(Vector2.Distance(expected, actual), 1e-4f, $"expected {expected}, got {actual}");

        string Wall(float x0, float y0, float x1, float y1) =>
            h.Execute(new AddWall(new Vector2(x0, y0), new Vector2(x1, y1), 0.2f, 2.7f)).WallId;

        string Refusal(LayoutCommand c)
        {
            var before = LayoutTests.Describe(L);
            var message = Assert.Throws<LayoutException>(() => h.Execute(c)).Message;
            Assert.AreEqual(before, LayoutTests.Describe(L), "a refused edit changes nothing");
            return message;
        }

        [Test]
        public void ChainedRoadsShareANode()
        {
            var a = Road(0, 0, 10, 0, 6, "tarmac");
            var b = Road(10, 0, 10, 8);
            Assert.AreEqual(2, L.Roads.Count);
            Assert.AreEqual(3, L.Nodes.Count);
            Assert.AreSame(L.GetRoad(a).End, L.GetRoad(b).Start);
            Assert.AreEqual(6f, L.GetRoad(a).Width);
            Assert.AreEqual("tarmac", L.GetRoad(a).StyleId);
            Assert.AreEqual(2, L.RoadsAt(L.GetRoad(a).End).Count());
        }

        [Test]
        public void UndoAndRedoReplayRoads()
        {
            Road(0, 0, 10, 0);
            var b = Road(10, 0, 10, 8);
            h.Execute(new RemoveRoad(b));
            Assert.AreEqual(1, L.Roads.Count);
            Assert.AreEqual(2, L.Nodes.Count, "the orphaned node goes with the road");
            h.Undo();
            Assert.AreEqual(2, L.Roads.Count);
            h.Undo();
            Assert.AreEqual(1, L.Roads.Count);
            h.Redo();
            h.Redo();
            Assert.AreEqual(1, L.Roads.Count);
        }

        [Test]
        public void RemovingANodeRemovesItsRoads()
        {
            var a = Road(0, 0, 10, 0);
            Road(10, 0, 10, 8);
            h.Execute(new RemoveNode(L.GetRoad(a).End.Id));
            Assert.IsEmpty(L.Roads);
            Assert.IsEmpty(L.Nodes);
        }

        [Test]
        public void AGameRuleCanRefuseARoad()
        {
            h.Rules.Add((c, before, after) => c is AddRoad && after.Roads.Count > 1 ? "One road only" : null);
            Road(0, 0, 10, 0);
            Assert.AreEqual("One road only", Refusal(new AddRoad(new Vector2(10, 0), new Vector2(10, 8), 6)));
            h.Undo();
            Assert.IsEmpty(L.Roads);
        }

        [Test]
        public void ShortNarrowOrDuplicateRoadsAreRefused()
        {
            Road(0, 0, 10, 0);
            Refusal(new AddRoad(new Vector2(0, 5), new Vector2(0.01f, 5), 6));
            Refusal(new AddRoad(new Vector2(0, 5), new Vector2(10, 5), 0));
            Refusal(new AddRoad(new Vector2(10, 0), Vector2.zero, 6));
        }

        [Test]
        public void ARoadCantEndOnAWallsNode()
        {
            Wall(0, 0, 4, 0);
            StringAssert.Contains("walls and roads", Refusal(new AddRoad(new Vector2(4, 0), new Vector2(4, 10), 6)));
        }

        [Test]
        public void AWallCantEndOnARoadsNode()
        {
            Road(0, 0, 10, 0);
            StringAssert.Contains("walls and roads", Refusal(new AddWall(new Vector2(10, 0), new Vector2(10, 4), 0.2f, 2.7f)));
        }

        [Test]
        public void NodesOfWallsAndRoadsCantMerge()
        {
            var w = Wall(0, 0, 4, 0);
            var r = Road(0, 10, 10, 10);
            Refusal(new MoveNode(L.GetRoad(r).Start.Id, new Vector2(4, 0)));
            Refusal(new MoveNode(L.GetWall(w).End.Id, new Vector2(10, 10)));
            Refusal(new MoveNode(L.GetRoad(r).Start.Id, new Vector2(2, 0)));
        }

        [Test]
        public void ARoadEndingOnAWallDoesntSplitIt()
        {
            Wall(0, 0, 4, 0);
            Road(2, 0, 2, 10);
            Assert.AreEqual(1, L.Walls.Count);
            Assert.AreEqual(4, L.Nodes.Count);
        }

        [Test]
        public void RoadNodesMergeLikeWallNodes()
        {
            var a = Road(0, 0, 10, 0);
            var b = Road(20, 0, 20, 10);
            var moved = h.Execute(new MoveNode(L.GetRoad(b).Start.Id, new Vector2(10, 0)));
            Assert.AreEqual(L.GetRoad(a).End.Id, moved.ResultNodeId);
            Assert.AreSame(L.GetRoad(a).End, L.GetRoad(b).Start);
            Assert.AreEqual(3, L.Nodes.Count);
        }

        [Test]
        public void RoadsDontChangeWhatWallsEnclose()
        {
            var corners = new Vector2[] { new(0, 0), new(4, 0), new(4, 4), new(0, 4) };
            for (int i = 0; i < 4; i++) h.Execute(new AddWall(corners[i], corners[(i + 1) % 4], 0.2f, 2.7f));
            Road(-5, -5, 10, -5);
            Assert.AreEqual(1, L.EnclosedSpaces().Count);
            Assert.IsEmpty(L.OpenEnds());
        }

        [Test]
        public void RoadsRoundTripThroughJson()
        {
            Wall(0, 0, 4, 0);
            var a = Road(0, 10, 10, 10, 7.5f, "tarmac");
            Road(10, 10, 10, 20);
            var json = LayoutJson.ToJson(L);
            StringAssert.Contains("\"roads\"", json);
            var loaded = LayoutJson.FromJson(json);
            Assert.AreEqual(LayoutTests.Describe(L), LayoutTests.Describe(loaded));
            Assert.AreEqual(7.5f, loaded.GetRoad(a).Width);
            Assert.AreEqual("tarmac", loaded.GetRoad(a).StyleId);
        }

        [Test]
        public void LayoutsWithoutRoadsStillLoad()
        {
            Wall(0, 0, 4, 0);
            var json = LayoutJson.ToJson(L).Replace($"\"version\": {LayoutJson.Version}", "\"version\": 4");
            json = System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"roads\": \\[\\s*\\]", "");
            StringAssert.DoesNotContain("roads", json);
            var loaded = LayoutJson.FromJson(json);
            Assert.IsEmpty(loaded.Roads);
            Assert.AreEqual(1, loaded.Walls.Count);
        }

        [Test]
        public void AFileWithANodeJoiningWallsAndRoadsIsRefused()
        {
            var json = string.Join("", "{'version':5,'nextId':5,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':4,'y':0},{'id':'node-3','x':4,'y':10}],",
                "'walls':[{'id':'wall-4','start':'node-1','end':'node-2','thickness':0.2,'height':2.7,'openings':[]}],",
                "'roads':[{'id':'road-5','start':'node-2','end':'node-3','width':6}]}").Replace('\'', '"');
            StringAssert.Contains("walls and roads", Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json)).Message);
        }

        // ---------- joins, splits and crossings ----------

        [Test]
        public void EndingMidRoadSplitsItKeepingItsWidthAndStyle()
        {
            var main = Road(0, 0, 20, 0, 8, "tarmac");
            Road(10, 0, 10, 10);
            Assert.AreEqual(3, L.Roads.Count);
            Assert.AreEqual(4, L.Nodes.Count);
            var n = NodeAt(10, 0);
            Assert.AreEqual(3, L.RoadsAt(n).Count());
            var halves = L.RoadsAt(n).Where(r => r.Id != L.Roads.Last().Id).ToList();
            Assert.AreSame(n, L.GetRoad(main).End);
            foreach (var half in halves)
            {
                Assert.AreEqual(8f, half.Width);
                Assert.AreEqual("tarmac", half.StyleId);
                Assert.AreEqual(Vector2.zero, half.StartHandle, "a straight road's halves stay straight");
                Assert.AreEqual(Vector2.zero, half.EndHandle);
                Assert.AreEqual(10f, half.Length, 1e-3);
            }
        }

        [Test]
        public void SplittingACurvedRoadKeepsItsCurve()
        {
            var a = Road(0, 0, 20, 0);
            Road(20, 0, 20, 20, smooth: true);
            var original = L.Clone().GetRoad(a);
            var at = original.PointAt(0.3f);
            Road(at.x, at.y, at.x - 5, at.y + 10);
            var halves = L.Roads.Where(r => r.Id != L.Roads.Last().Id && !r.Touches(NodeAt(20, 20))).ToList();
            Assert.AreEqual(2, halves.Count);
            Assert.AreEqual(original.Length, halves.Sum(r => r.Length), 1e-2);
            foreach (var half in halves)
                for (float u = 0; u <= 1; u += 0.05f)
                {
                    var p = half.PointAt(u);
                    Assert.Less(Vector2.Distance(p, original.PointAt(original.Nearest(p))), 1e-3f, $"{half.Id} at {u}");
                }
            var n = NodeAt(at.x, at.y);
            Assert.AreEqual(-1f, Vector2.Dot(halves[0].HandleAt(n).normalized, halves[1].HandleAt(n).normalized), 1e-4, "the halves stay in line");
        }

        [Test]
        public void SplitsAndJoinsUndoAndRedo()
        {
            Road(0, 0, 20, 0);
            var before = LayoutTests.Describe(L);
            Road(10, 0, 10, 10);
            var after = LayoutTests.Describe(L);
            h.Undo();
            Assert.AreEqual(before, LayoutTests.Describe(L));
            h.Redo();
            Assert.AreEqual(after, LayoutTests.Describe(L));
        }

        [Test]
        public void MovingARoadNodeOntoAnotherRoadSplitsIt()
        {
            Road(0, 0, 20, 0);
            var b = Road(10, 5, 10, 15);
            var moved = h.Execute(new MoveNode(L.GetRoad(b).Start.Id, new Vector2(10, 0)));
            Assert.AreEqual(3, L.Roads.Count);
            Assert.AreEqual(3, L.RoadsAt(L.GetNode(moved.ResultNodeId)).Count());
            Assert.AreSame(L.GetNode(moved.ResultNodeId), L.GetRoad(b).Start);
        }

        [Test]
        public void ARoadCrossingAnotherWithoutANodeIsRefused()
        {
            Road(0, 0, 20, 0);
            StringAssert.Contains("cross", Refusal(new AddRoad(new Vector2(10, -5), new Vector2(10, 5), 6)));
            var b = Road(10, 5, 10, 15);
            StringAssert.Contains("cross", Refusal(new MoveNode(L.GetRoad(b).Start.Id, new Vector2(10, -5))));
            var c = Road(0, 20, 20, 20, width: 1);
            StringAssert.Contains("cross", Refusal(new SetRoadHandle(c, L.GetRoad(c).Start.Id, new Vector2(5, -40))));
        }

        [Test]
        public void AnXIsDrawnToTheOtherRoadAndOnFromThere()
        {
            Road(0, 0, 20, 0);
            Road(10, -10, 10, 0);
            Road(10, 0, 10, 10);
            Assert.AreEqual(4, L.RoadsAt(NodeAt(10, 0)).Count());
            Assert.AreEqual(5, L.Nodes.Count);
        }

        [Test]
        public void RoadsEndingOnAnotherRoadWithoutANodeDontCross()
        {
            Road(0, 0, 20, 0);
            var b = Road(10, 5, 10, 15);
            h.Execute(new MoveNode(L.GetRoad(b).Start.Id, new Vector2(10, 0), connect: false));
            Assert.AreEqual(2, L.Roads.Count);
        }

        [Test]
        public void AFileWithCrossingRoadsIsRefused()
        {
            var json = string.Join("", "{'version':6,'nextId':6,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':20,'y':0},{'id':'node-3','x':10,'y':-5},{'id':'node-4','x':10,'y':5}],",
                "'roads':[{'id':'road-5','start':'node-1','end':'node-2','width':6},{'id':'road-6','start':'node-3','end':'node-4','width':6}]}").Replace('\'', '"');
            StringAssert.Contains("cross", Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json)).Message);
        }

        // ---------- handles ----------

        [Test]
        public void ARoadWithoutHandlesIsStraight()
        {
            var a = L.GetRoad(Road(0, 0, 10, 0));
            Assert.AreEqual(Vector2.zero, a.StartHandle);
            Assert.AreEqual(Vector2.zero, a.EndHandle);
            AreEqual(new Vector2(5, 0), a.PointAt(0.5f));
            Assert.AreEqual(10f, a.Length, 1e-3);
            Assert.IsTrue(float.IsPositiveInfinity(a.MinRadius) || a.MinRadius > 1e4f);
        }

        [Test]
        public void ASmoothRoadCurvesThroughTheNodeItShares()
        {
            var a = Road(0, 0, 10, 0);
            var b = Road(10, 0, 10, 10, smooth: true);
            var (ra, rb) = (L.GetRoad(a), L.GetRoad(b));
            Vector2 expected = new Vector2(1, 1).normalized * 10 / 3f;
            AreEqual(expected, rb.StartHandle);
            AreEqual(-expected, ra.EndHandle);
            Assert.AreEqual(Vector2.zero, ra.StartHandle, "the far ends stay free");
            Assert.AreEqual(Vector2.zero, rb.EndHandle);
            Assert.Greater(ra.Length, 10f);
            Assert.Greater(Vector2.Distance(ra.PointAt(0.5f), new Vector2(5, 0)), 0.5f);
        }

        [Test]
        public void AStraightRoadLeavesTheRoadItJoinsAlone()
        {
            var a = Road(0, 0, 10, 0);
            var b = Road(10, 0, 10, 10);
            Assert.AreEqual(Vector2.zero, L.GetRoad(a).EndHandle);
            Assert.AreEqual(Vector2.zero, L.GetRoad(b).StartHandle);
        }

        [Test]
        public void ClosingALoopSmoothsBothEnds()
        {
            Road(0, 0, 20, 0);
            Road(20, 0, 20, 20, smooth: true);
            Road(20, 20, 0, 20, smooth: true);
            var last = L.GetRoad(Road(0, 20, 0, 0, smooth: true));
            Assert.AreNotEqual(Vector2.zero, last.StartHandle);
            Assert.AreNotEqual(Vector2.zero, last.EndHandle);
            Assert.IsTrue(L.Roads.All(r => r.StartHandle != Vector2.zero && r.EndHandle != Vector2.zero));
        }

        [Test]
        public void AHandleAtATwoRoadNodeMovesItsPartner()
        {
            var a = Road(0, 0, 10, 0);
            var b = Road(10, 0, 20, 0, smooth: true);
            var n = NodeAt(10, 0);
            h.Execute(new SetRoadHandle(b, n.Id, new Vector2(3, 1)));
            AreEqual(new Vector2(3, 1), L.GetRoad(b).StartHandle);
            AreEqual(new Vector2(-3, -1), L.GetRoad(a).EndHandle);
            Assert.AreEqual(new Vector2(3, 1), L.GetRoad(b).HandleAt(n));
        }

        [Test]
        public void BrokenHandlesMoveAlone()
        {
            var a = Road(0, 0, 10, 0);
            var b = Road(10, 0, 20, 0, smooth: true);
            var n = NodeAt(10, 0).Id;
            h.Execute(new SetRoadHandle(b, n, new Vector2(3, 1), broken: true));
            AreEqual(new Vector2(3, 1), L.GetRoad(b).StartHandle);
            AreEqual(new Vector2(-10 / 3f, 0), L.GetRoad(a).EndHandle);
            Assert.IsTrue(L.GetNode(n).HandlesBroken);

            h.Execute(new SetRoadHandle(b, n, new Vector2(3, -1), broken: true));
            AreEqual(new Vector2(-10 / 3f, 0), L.GetRoad(a).EndHandle);

            h.Execute(new SetRoadHandle(a, n, new Vector2(-2, 0)));
            Assert.IsFalse(L.GetNode(n).HandlesBroken, "joined again");
            AreEqual(new Vector2(2, 0), L.GetRoad(b).StartHandle);
        }

        [Test]
        public void AtAJunctionOfThreeRoadsEachHandleMovesAlone()
        {
            var a = Road(0, 0, 10, 0);
            var b = Road(10, 0, 20, 0, smooth: true);
            var branch = Road(10, 0, 10, 10, smooth: true);
            Assert.AreEqual(Vector2.zero, L.GetRoad(branch).StartHandle, "a third road isn't smoothed");
            var before = L.GetRoad(a).EndHandle;
            h.Execute(new SetRoadHandle(branch, NodeAt(10, 0).Id, new Vector2(1, 3)));
            Assert.AreEqual(before, L.GetRoad(a).EndHandle);
            Assert.AreEqual(-before, L.GetRoad(b).StartHandle);
        }

        [Test]
        public void HandlesMoveWithTheirNodeAndAreUndone()
        {
            var a = Road(0, 0, 10, 0);
            Road(10, 0, 20, 5, smooth: true);
            var n = NodeAt(10, 0).Id;
            var smoothed = L.GetRoad(a).EndHandle;
            h.Execute(new SetRoadHandle(a, n, new Vector2(-4, -1)));
            h.Execute(new MoveNode(n, new Vector2(11, 1)));
            AreEqual(new Vector2(-4, -1), L.GetRoad(a).EndHandle);
            h.Undo();
            h.Undo();
            AreEqual(smoothed, L.GetRoad(a).EndHandle);
            h.Undo();
            Assert.AreEqual(Vector2.zero, L.GetRoad(a).EndHandle);
        }

        [Test]
        public void ABendTighterThanHalfTheRoadsWidthIsRefused()
        {
            var a = Road(0, 0, 10, 0);
            StringAssert.Contains("tighter than half its width (3 m)", Refusal(new SetRoadHandle(a, NodeAt(10, 0).Id, new Vector2(0, 8))));
            StringAssert.Contains("tighter than half its width", Refusal(new AddRoad(new Vector2(10, 0), new Vector2(0, 2), 6, smooth: true)));
            Road(10, 0, 0, 2, smooth: false);
            Road(30, 0, 40, 0, width: 2);
            h.Execute(new SetRoadHandle(L.Roads.Last().Id, NodeAt(40, 0).Id, new Vector2(0, 4)));
        }

        [Test]
        public void HandlesMustBeOnTheRoadsOwnEnd()
        {
            var a = Road(0, 0, 10, 0);
            Road(20, 0, 30, 0);
            Refusal(new SetRoadHandle(a, NodeAt(20, 0).Id, Vector2.one));
        }

        [Test]
        public void HandlesRoundTripThroughJson()
        {
            Road(0, 0, 10, 0);
            var b = Road(10, 0, 10, 10, smooth: true);
            h.Execute(new SetRoadHandle(b, NodeAt(10, 0).Id, new Vector2(1, 3), broken: true));
            var json = LayoutJson.ToJson(L);
            StringAssert.Contains($"\"version\": {LayoutJson.Version}", json);
            var loaded = LayoutJson.FromJson(json);
            Assert.AreEqual(LayoutTests.Describe(L), LayoutTests.Describe(loaded));
            Assert.IsTrue(loaded.GetNode(NodeAt(10, 0).Id).HandlesBroken);
            Assert.AreEqual(new Vector2(1, 3), loaded.GetRoad(b).StartHandle);
        }

        [Test]
        public void RoadsFromVersion5FilesAreStraight()
        {
            var json = string.Join("", "{'version':5,'nextId':3,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':10,'y':0}],",
                "'roads':[{'id':'road-3','start':'node-1','end':'node-2','width':6}]}").Replace('\'', '"');
            var road = LayoutJson.FromJson(json).GetRoad("road-3");
            Assert.AreEqual(Vector2.zero, road.StartHandle);
            Assert.AreEqual(Vector2.zero, road.EndHandle);
        }

        [Test]
        public void AFileWithATooTightBendIsRefused()
        {
            var json = string.Join("", "{'version':6,'nextId':3,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':10,'y':0}],",
                "'roads':[{'id':'road-3','start':'node-1','end':'node-2','width':6,'endHandle':{'x':0,'y':8}}]}").Replace('\'', '"');
            StringAssert.Contains("half its width", Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json)).Message);
        }
    }
}
