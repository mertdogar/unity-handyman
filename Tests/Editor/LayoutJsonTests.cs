using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class LayoutJsonTests
    {
        static LayoutHistory Furnished()
        {
            var h = new LayoutHistory();
            var front = h.Execute(new AddWall(new Vector2(0, 0), new Vector2(6, 0), 0.2f, 2.7f)).WallId;
            h.Execute(new AddWall(new Vector2(6, 0), new Vector2(6, 4), 0.25f, 3f, "brick"));
            h.Execute(new AddWall(new Vector2(3, 0), new Vector2(3, 4), 0.15f, 2.7f));
            h.Execute(new AddOpening(h.Layout.Walls.First(w => w.Id == front).Id, OpeningKind.Door,
                new OpeningShape { Offset = 0.5f, Width = 0.9f, Height = 2.1f, HingeAtEnd = true, SwingFlipped = true }));
            h.Execute(new AddOpening(h.Layout.Walls[1].Id, OpeningKind.Window, new OpeningShape { Offset = 1, Width = 1.5f, Height = 1.2f, Sill = 0.9f }));
            h.Execute(new PlaceObject("sofa", new Vector2(1.5f, 3.2f), 180, new Vector3(1.25f, 1, 0.8f)));
            h.Execute(new PlaceObject("monitor", new Vector2(4, 3.5f), 90, null, 0.92f));
            return h;
        }

        static string Json(params string[] lines) => string.Join("\n", lines).Replace('\'', '"');

        [Test]
        public void SaveThenLoadGivesTheSameLayout()
        {
            var original = Furnished().Layout;
            var loaded = LayoutJson.FromJson(LayoutJson.ToJson(original));
            Assert.AreEqual(LayoutTests.Describe(original), LayoutTests.Describe(loaded));
            Assert.AreEqual(original.Nodes.Count, loaded.Nodes.Count);
        }

        [Test]
        public void SavedFileIsVersioned()
        {
            StringAssert.Contains("\"version\": 5", LayoutJson.ToJson(new Layout()));
        }

        [Test]
        public void EmptyLayoutRoundTrips()
        {
            var loaded = LayoutJson.FromJson(LayoutJson.ToJson(new Layout()));
            Assert.AreEqual(0, loaded.Walls.Count);
        }

        [Test]
        public void EditingALoadedLayoutNeverReusesIds()
        {
            var original = Furnished().Layout;
            var h = new LayoutHistory(LayoutJson.FromJson(LayoutJson.ToJson(original)));
            var id = h.Execute(new PlaceObject("lamp", Vector2.one)).ObjectId;
            var all = original.Nodes.Select(n => n.Id).Concat(original.Walls.Select(w => w.Id)).Concat(original.Objects.Select(o => o.Id))
                .Concat(original.Walls.SelectMany(w => w.Openings).Select(o => o.Id));
            CollectionAssert.DoesNotContain(all.ToList(), id);
        }

        [Test]
        public void StaleNextIdInAHandEditedFileIsCorrected()
        {
            var json = LayoutJson.ToJson(Furnished().Layout).Replace("\"nextId\": ", "\"nextId\": 0, \"_was\": ");
            var h = new LayoutHistory(LayoutJson.FromJson(json));
            var id = h.Execute(new PlaceObject("lamp", Vector2.one)).ObjectId;
            Assert.AreEqual(1, h.Layout.Objects.Count(o => o.Id == id));
            Assert.AreEqual(h.Layout.Objects.Count, h.Layout.Objects.Select(o => o.Id).Distinct().Count());
        }

        [Test]
        public void OtherVersionsAreRefused()
        {
            var e = Assert.Throws<LayoutException>(() => LayoutJson.FromJson("{\"version\": 6}"));
            StringAssert.Contains("version 6", e.Message);
        }

        [Test]
        public void ElevationAndPerAxisScaleAreSaved()
        {
            var json = LayoutJson.ToJson(Furnished().Layout);
            StringAssert.Contains("\"elevation\"", json);
            var loaded = LayoutJson.FromJson(json);
            Assert.AreEqual(new Vector3(1.25f, 1, 0.8f), loaded.Objects.Single(o => o.PlaceableId == "sofa").Scale);
            Assert.AreEqual(0.92f, loaded.Objects.Single(o => o.PlaceableId == "monitor").Elevation, 1e-6);
        }

        [Test]
        public void Version1FilesStillLoadWithUniformScaleOnTheFloor()
        {
            var json = Json(
                "{'version':1,'nextId':5,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':4,'y':0}],",
                "'walls':[{'id':'wall-3','start':'node-1','end':'node-2','thickness':0.2,'height':2.7,'style':'',",
                "'openings':[{'id':'door-4','kind':'door','offset':1,'width':0.9,'height':2.1}]}],",
                "'objects':[{'id':'object-5','placeable':'sofa','x':1.5,'y':2,'rotation':90,'scale':1.25}]}");
            var layout = LayoutJson.FromJson(json);
            var o = layout.Objects.Single();
            Assert.AreEqual(new Vector3(1.25f, 1.25f, 1.25f), o.Scale);
            Assert.AreEqual(0f, o.Elevation);
            Assert.AreEqual(90f, o.Rotation);
            Assert.AreEqual(1, layout.Walls.Single().Openings.Count);
            StringAssert.Contains("\"version\": 5", LayoutJson.ToJson(layout));
        }

        [Test]
        public void ObjectsWithoutAValidScaleAreRefused()
        {
            var json = Json(
                "{'version':2,'nextId':1,'nodes':[],'walls':[],",
                "'objects':[{'id':'object-1','placeable':'rug','x':0,'y':0,'elevation':0,'rotation':0,'scale':{'x':2,'y':0,'z':2}}]}");
            var e = Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json));
            StringAssert.Contains("object-1", e.Message);
        }

        [Test]
        public void ElementDataIsSaved()
        {
            var h = Furnished();
            var wall = h.Layout.Walls[0].Id;
            var door = h.Layout.Walls[0].Openings[0].Id;
            var sofa = h.Layout.Objects[0].Id;
            h.Execute(new SetData(wall, "paint", "sage"));
            h.Execute(new SetData(door, "locked", "true"));
            h.Execute(new SetData(sofa, "owner", "player \"one\""));
            var loaded = LayoutJson.FromJson(LayoutJson.ToJson(h.Layout));
            Assert.AreEqual("sage", loaded.GetWall(wall).Data["paint"]);
            Assert.AreEqual("true", loaded.GetOpening(door, out _).Data["locked"]);
            Assert.AreEqual("player \"one\"", loaded.GetObject(sofa).Data["owner"]);
        }

        [Test]
        public void Version2FilesLoadWithoutData()
        {
            var json = Json(
                "{'version':2,'nextId':1,'nodes':[],'walls':[],",
                "'objects':[{'id':'object-1','placeable':'rug','x':0,'y':0,'elevation':0,'rotation':0,'scale':{'x':1,'y':1,'z':1}}]}");
            Assert.AreEqual(0, LayoutJson.FromJson(json).Objects.Single().Data.Count);
        }

        [Test]
        public void DuplicateDataKeysAreRefused()
        {
            var json = Json(
                "{'version':3,'nextId':1,'nodes':[],'walls':[],",
                "'objects':[{'id':'object-1','placeable':'rug','x':0,'y':0,'elevation':0,'rotation':0,'scale':{'x':1,'y':1,'z':1},",
                "'data':[{'key':'owner','value':'a'},{'key':'owner','value':'b'}]}]}");
            StringAssert.Contains("owner", Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json)).Message);
        }

        [Test]
        public void MalformedJsonIsRefused()
        {
            Assert.Throws<LayoutException>(() => LayoutJson.FromJson("{ not json"));
            Assert.Throws<LayoutException>(() => LayoutJson.FromJson(""));
        }

        [Test]
        public void MissingNodeReferencesAreRefused()
        {
            var json = Json(
                "{'version':1,'nextId':3,",
                "'nodes':[{'id':'node-1','x':0,'y':0}],",
                "'walls':[{'id':'wall-2','start':'node-1','end':'node-9','thickness':0.2,'height':2.7,'openings':[]}]}");
            var e = Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json));
            StringAssert.Contains("node-9", e.Message);
        }

        [Test]
        public void DuplicateIdsAreRefused()
        {
            var json = Json(
                "{'version':1,'nextId':3,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-1','x':4,'y':0}],",
                "'walls':[]}");
            Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json));
        }

        [Test]
        public void OpeningsThatDoNotFitAreRefused()
        {
            var json = Json(
                "{'version':1,'nextId':4,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':2,'y':0}],",
                "'walls':[{'id':'wall-3','start':'node-1','end':'node-2','thickness':0.2,'height':2.7,",
                "'openings':[{'id':'door-4','kind':'door','offset':1.5,'width':0.9,'height':2.1}]}]}");
            Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json));
        }

        [Test]
        public void UnknownOpeningKindsAreRefused()
        {
            var json = Json(
                "{'version':1,'nextId':4,",
                "'nodes':[{'id':'node-1','x':0,'y':0},{'id':'node-2','x':4,'y':0}],",
                "'walls':[{'id':'wall-3','start':'node-1','end':'node-2','thickness':0.2,'height':2.7,",
                "'openings':[{'id':'arch-4','kind':'arch','offset':1,'width':0.9,'height':2.1}]}]}");
            var e = Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json));
            StringAssert.Contains("arch", e.Message);
        }

        [Test]
        public void OrphanNodesAreRefused()
        {
            var json = Json("{'version':1,'nextId':1,'nodes':[{'id':'node-1','x':0,'y':0}],'walls':[]}");
            Assert.Throws<LayoutException>(() => LayoutJson.FromJson(json));
        }

        [Test]
        public void ViewLoadsAndSavesAndStartsAFreshHistory()
        {
            var go = new GameObject("Layout");
            try
            {
                var view = go.AddComponent<LayoutView>();
                var styleless = Furnished();
                styleless.Execute(new SetWall(styleless.Layout.Walls[1].Id, 0.25f, 3f));
                foreach (var id in styleless.Layout.Objects.Select(o => o.Id).ToList()) styleless.Execute(new RemoveObject(id));
                var json = LayoutJson.ToJson(styleless.Layout);

                view.Load(json);
                Assert.AreEqual(json, view.Save());
                Assert.IsFalse(view.History.CanUndo);
                Assert.AreEqual(styleless.Layout.Walls.Count, go.GetComponentsInChildren<LayoutElement>().Count(e => e.Kind == LayoutElementKind.Wall));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
