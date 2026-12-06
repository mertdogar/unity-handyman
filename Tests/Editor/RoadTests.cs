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

        string Road(float x0, float y0, float x1, float y1, float width = 6, string style = null) =>
            h.Execute(new AddRoad(new Vector2(x0, y0), new Vector2(x1, y1), width, style)).RoadId;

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
            var json = LayoutJson.ToJson(L).Replace("\"version\": 5", "\"version\": 4");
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
    }
}
