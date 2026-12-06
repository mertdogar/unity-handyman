using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class LayoutTests
    {
        LayoutHistory h;
        Layout L => h.Layout;

        [SetUp] public void SetUp() => h = new LayoutHistory();

        string Wall(float x1, float y1, float x2, float y2, float t = 0.2f, float height = 2.7f) =>
            h.Execute(new AddWall(new Vector2(x1, y1), new Vector2(x2, y2), t, height)).WallId;

        string Door(string wall, float offset, float width = 0.9f, float height = 2.1f) =>
            h.Execute(new AddOpening(wall, OpeningKind.Door, new OpeningShape { Offset = offset, Width = width, Height = height })).OpeningId;

        string Window(string wall, float offset, float sill, float width = 1f, float height = 1f) =>
            h.Execute(new AddOpening(wall, OpeningKind.Window, new OpeningShape { Offset = offset, Width = width, Height = height, Sill = sill })).OpeningId;

        internal static string Describe(Layout l) =>
            string.Join("|", l.Walls.Select(w => $"{w.Id}:{w.Start.Id}({w.Start.Position.x:0.##},{w.Start.Position.y:0.##})->{w.End.Id}({w.End.Position.x:0.##},{w.End.Position.y:0.##}) t{w.Thickness:0.###} h{w.Height:0.###} s{w.StyleId}{D(w.Data)}[{string.Join(",", w.Openings.Select(o => $"{o.Id}:{o.Kind}@{o.Shape.Offset:0.##}w{o.Shape.Width:0.##}h{o.Shape.Height:0.##}s{o.Shape.Sill:0.##}{(o.Shape.HingeAtEnd ? "E" : "")}{(o.Shape.SwingFlipped ? "F" : "")}{D(o.Data)}"))}]"))
            + "#" + string.Join("|", l.Objects.Select(o => $"{o.Id}:{o.PlaceableId}({o.Position.x:0.##},{o.Position.y:0.##})e{o.Elevation:0.##}r{o.Rotation:0}s{o.Scale.x:0.##},{o.Scale.y:0.##},{o.Scale.z:0.##}{D(o.Data)}"))
            + "#" + string.Join("|", l.Roads.Select(r => $"{r.Id}:{r.Start.Id}({r.Start.Position.x:0.##},{r.Start.Position.y:0.##}){H(r.Start, r.StartHandle)}->{r.End.Id}({r.End.Position.x:0.##},{r.End.Position.y:0.##}){H(r.End, r.EndHandle)} w{r.Width:0.###} s{r.StyleId}"))
            + "#" + string.Join("|", l.Tracks.Select(t => $"{t.Id}:{t.Name}[{string.Join(",", t.Route)}]@{t.StartLine:0.###}"));

        static string H(Node n, Vector2 handle) => $"[{handle.x:0.###},{handle.y:0.###}{(n.HandlesBroken ? " broken" : "")}]";

        static string D(System.Collections.Generic.IReadOnlyDictionary<string, string> d) =>
            d.Count == 0 ? "" : "{" + string.Join(";", d.OrderBy(p => p.Key, System.StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}")) + "}";

        // ---------- walls and junctions ----------

        [Test]
        public void ChainedWallsShareANode()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            Assert.AreEqual(2, L.Walls.Count);
            Assert.AreEqual(3, L.Nodes.Count);
            Assert.AreSame(L.Walls[0].End, L.Walls[1].Start);
        }

        [Test]
        public void LCornerExtendsBothWallsByHalfTheOtherThickness()
        {
            var a = L.GetWall(Wall(0, 0, 4, 0, t: 0.2f));
            Wall(4, 0, 4, 3, t: 0.4f);
            a = L.GetWall(a.Id);
            var b = L.Walls[1];
            Assert.AreEqual(0.2f, LayoutGeometry.EndExtension(L, a, a.End), 1e-5);
            Assert.AreEqual(0f, LayoutGeometry.EndExtension(L, a, a.Start), 1e-5);
            Assert.AreEqual(0.1f, LayoutGeometry.EndExtension(L, b, b.Start), 1e-5);
        }

        [Test]
        public void CollinearWallsDoNotExtendIntoEachOther()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 8, 0);
            var a = L.Walls[0];
            Assert.AreEqual(0f, LayoutGeometry.EndExtension(L, a, a.End), 1e-5);
        }

        [Test]
        public void WallEndingOnAnotherWallMakesATJunction()
        {
            Wall(0, 0, 6, 0);
            Wall(3, 0, 3, 4);
            Assert.AreEqual(3, L.Walls.Count);
            var junction = L.FindNode(new Vector2(3, 0), 0.01f);
            Assert.NotNull(junction);
            Assert.AreEqual(3, L.WallsAt(junction).Count());
            var stem = L.Walls.Single(w => Mathf.Abs(w.Direction.y) > 0.5f);
            Assert.AreEqual(0.1f, LayoutGeometry.EndExtension(L, stem, junction), 1e-5);
        }

        [Test]
        public void SplittingAWallMovesOpeningsToTheCorrectHalf()
        {
            var w = Wall(0, 0, 6, 0);
            var left = Window(w, 1, 1);
            var right = Window(w, 4, 1);
            Wall(3, 0, 3, 4);
            var leftWall = L.GetOpening(left, out var lw);
            var rightOpening = L.GetOpening(right, out var rw);
            Assert.AreNotSame(lw, rw);
            Assert.AreEqual(1f, leftWall.Shape.Offset, 1e-5);
            Assert.AreEqual(1f, rightOpening.Shape.Offset, 1e-5);
        }

        [Test]
        public void SplittingThroughAnOpeningIsRefusedAndChangesNothing()
        {
            var w = Wall(0, 0, 6, 0);
            Door(w, 2.5f, width: 1f);
            var before = Describe(L);
            Assert.Throws<LayoutException>(() => Wall(3, 0, 3, 4));
            Assert.AreEqual(before, Describe(L));
        }

        [Test]
        public void TooShortOrDuplicateWallsAreRefused()
        {
            Wall(0, 0, 4, 0);
            Assert.Throws<LayoutException>(() => Wall(1, 1, 1.01f, 1));
            Assert.Throws<LayoutException>(() => Wall(4, 0, 0, 0));
            Assert.AreEqual(1, L.Walls.Count);
        }

        [Test]
        public void RemovingAWallPrunesOnlyOrphanNodes()
        {
            var a = Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            h.Execute(new RemoveWall(a));
            Assert.AreEqual(1, L.Walls.Count);
            Assert.AreEqual(2, L.Nodes.Count);
        }

        [Test]
        public void RemovingANodeRemovesItsWalls()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            Wall(4, 3, 0, 3);
            h.Execute(new RemoveNode(L.FindNode(new Vector2(4, 0), 0.01f).Id));
            Assert.AreEqual(1, L.Walls.Count);
            Assert.AreEqual(2, L.Nodes.Count);
        }

        // ---------- moving and connecting ----------

        [Test]
        public void DroppingANodeOnAnotherMergesThem()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            Wall(4, 3, 0, 3.5f);
            var loose = L.FindNode(new Vector2(0, 3.5f), 0.01f);
            var result = h.Execute(new MoveNode(loose.Id, new Vector2(0, 0)));
            Assert.AreEqual(3, L.Nodes.Count);
            Assert.AreEqual(L.FindNode(Vector2.zero, 0.01f).Id, result.ResultNodeId);
            Assert.AreEqual(2, L.WallsAt(L.GetNode(result.ResultNodeId)).Count());
        }

        [Test]
        public void MergingRemovesTheWallBetweenTheMergedNodesAndDuplicates()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            var end = L.FindNode(new Vector2(4, 3), 0.01f);
            h.Execute(new MoveNode(end.Id, new Vector2(4, 0)));
            Assert.AreEqual(1, L.Walls.Count);
        }

        [Test]
        public void DroppingANodeOnAWallMakesATJunction()
        {
            Wall(0, 0, 6, 0);
            Wall(3, 2, 3, 5);
            var end = L.FindNode(new Vector2(3, 2), 0.01f);
            h.Execute(new MoveNode(end.Id, new Vector2(3, 0)));
            Assert.AreEqual(3, L.Walls.Count);
            Assert.AreEqual(3, L.WallsAt(L.FindNode(new Vector2(3, 0), 0.01f)).Count());
        }

        [Test]
        public void MovingWithoutConnectLeavesNodesApart()
        {
            Wall(0, 0, 6, 0);
            Wall(3, 2, 3, 5);
            var end = L.FindNode(new Vector2(3, 2), 0.01f);
            h.Execute(new MoveNode(end.Id, new Vector2(3, 0), connect: false));
            Assert.AreEqual(2, L.Walls.Count);
            Assert.AreEqual(4, L.Nodes.Count);
        }

        [Test]
        public void ShrinkingAWallBelowItsDoorIsRefused()
        {
            var w = Wall(0, 0, 6, 0);
            Door(w, 4f);
            var end = L.GetWall(w).End;
            var before = Describe(L);
            Assert.Throws<LayoutException>(() => h.Execute(new MoveNode(end.Id, new Vector2(4.5f, 0))));
            Assert.AreEqual(before, Describe(L));
        }

        [Test]
        public void MovingAWallDragsConnectedWallsAlong()
        {
            Wall(0, 0, 4, 0);
            var side = Wall(4, 0, 4, 3);
            var top = Wall(4, 3, 0, 3);
            h.Execute(new MoveWall(side, new Vector2(1, 0)));
            Assert.AreEqual(5f, L.GetWall(top).Length, 1e-4);
            Assert.AreEqual(5f, L.Walls[0].Length, 1e-4);
        }

        [Test]
        public void LoweringAWallBelowItsWindowIsRefused()
        {
            var w = Wall(0, 0, 4, 0);
            Window(w, 1, sill: 1f, height: 1.2f);
            Assert.Throws<LayoutException>(() => h.Execute(new SetWall(w, 0.2f, 2f)));
            Assert.AreEqual(2.7f, L.GetWall(w).Height, 1e-5);
        }

        // ---------- openings ----------

        [Test]
        public void OpeningsMustFitAndNotOverlap()
        {
            var w = Wall(0, 0, 4, 0);
            Door(w, 1);
            Assert.Throws<LayoutException>(() => Door(w, 1.5f));
            Assert.Throws<LayoutException>(() => Door(w, 3.5f));
            Assert.Throws<LayoutException>(() => Window(w, 0.5f, sill: 2f, height: 1f));
            Assert.AreEqual(1, L.GetWall(w).Openings.Count);
        }

        [Test]
        public void AWindowCanSitAboveADoor()
        {
            var w = Wall(0, 0, 4, 0, height: 3.5f);
            Door(w, 1, height: 2.1f);
            Assert.DoesNotThrow(() => Window(w, 1, sill: 2.3f, height: 0.8f));
        }

        [Test]
        public void SolidPiecesLeaveTheOpeningEmpty()
        {
            var w = Wall(0, 0, 4, 0);
            Door(w, 1, width: 1f, height: 2f);
            var pieces = LayoutGeometry.SolidPieces(L, L.GetWall(w));
            float area = pieces.Sum(p => p.width * p.height);
            Assert.AreEqual(4f * 2.7f - 1f * 2f, area, 1e-4);
            var hole = new Rect(1, 0, 1, 2);
            Assert.IsFalse(pieces.Any(p => p.Overlaps(hole)));
        }

        [Test]
        public void SlidingAnOpeningIntoAnotherIsRefused()
        {
            var w = Wall(0, 0, 6, 0);
            Door(w, 0.5f);
            var win = Window(w, 3, sill: 0.5f);
            Assert.Throws<LayoutException>(() => h.Execute(new SetOpening(win, new OpeningShape { Offset = 0.8f, Width = 1, Height = 1, Sill = 0.5f })));
            Assert.DoesNotThrow(() => h.Execute(new SetOpening(win, new OpeningShape { Offset = 4, Width = 1, Height = 1, Sill = 0.5f })));
        }

        // ---------- placed objects ----------

        [Test]
        public void ObjectsCanBePlacedMovedAndRemoved()
        {
            var id = h.Execute(new PlaceObject("sofa", new Vector2(1, 2), 90)).ObjectId;
            Assert.AreEqual(Vector3.one, L.GetObject(id).Scale);
            Assert.AreEqual(0f, L.GetObject(id).Elevation);
            h.Execute(new SetObjectTransform(id, new Vector2(2, 2), 180, new Vector3(2.21f, 4f, 2.24f), 0.92f));
            var o = L.GetObject(id);
            Assert.AreEqual(new Vector2(2, 2), o.Position);
            Assert.AreEqual(180f, o.Rotation);
            Assert.AreEqual(new Vector3(2.21f, 4f, 2.24f), o.Scale);
            Assert.AreEqual(0.92f, o.Elevation);
            h.Execute(new RemoveObject(id));
            Assert.AreEqual(0, L.Objects.Count);
            Assert.Throws<LayoutException>(() => h.Execute(new PlaceObject("", Vector2.zero)));
        }

        [Test]
        public void ScaleMustBePositiveOnEveryAxisAndElevationFinite()
        {
            Assert.Throws<LayoutException>(() => h.Execute(new PlaceObject("rug", Vector2.zero, 0, new Vector3(1, 0, 1))));
            Assert.Throws<LayoutException>(() => h.Execute(new PlaceObject("rug", Vector2.zero, 0, new Vector3(-1, 1, 1))));
            Assert.Throws<LayoutException>(() => h.Execute(new PlaceObject("lamp", Vector2.zero, 0, null, float.NaN)));
            Assert.DoesNotThrow(() => h.Execute(new PlaceObject("pond", Vector2.zero, 0, null, -0.3f)));
            Assert.AreEqual(1, L.Objects.Count);
        }

        // ---------- history ----------

        [Test]
        public void UndoAndRedoRestoreExactState()
        {
            var w = Wall(0, 0, 4, 0);
            var s0 = Describe(L);
            Door(w, 1);
            var s1 = Describe(L);
            h.Execute(new PlaceObject("table", new Vector2(2, 2)));
            var s2 = Describe(L);

            h.Undo(); Assert.AreEqual(s1, Describe(L));
            h.Undo(); Assert.AreEqual(s0, Describe(L));
            h.Redo(); Assert.AreEqual(s1, Describe(L));
            h.Redo(); Assert.AreEqual(s2, Describe(L));
        }

        [Test]
        public void NewEditAfterUndoDropsTheRedoBranch()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            h.Undo();
            Wall(4, 0, 8, 0);
            Assert.IsFalse(h.CanRedo);
            Assert.AreEqual(2, h.Applied.Count());
        }

        [Test]
        public void IdsAreStableAcrossUndoAndRedo()
        {
            var w = Wall(0, 0, 4, 0);
            var d = Door(w, 1);
            h.Undo(); h.Redo();
            Assert.AreEqual(OpeningKind.Door, L.GetOpening(d, out var wall).Kind);
            Assert.AreEqual(w, wall.Id);
        }

        [Test]
        public void FailedEditsAreNotRecorded()
        {
            var w = Wall(0, 0, 4, 0);
            Assert.Throws<LayoutException>(() => Door(w, 10));
            Assert.AreEqual(1, h.Applied.Count());
        }

        [Test]
        public void ReplayingTheSameCommandsOnAFreshLayoutGivesTheSameLayout()
        {
            Wall(0, 0, 6, 0);
            Wall(3, 0, 3, 4);
            Door(L.Walls[0].Id, 0.5f);
            h.Execute(new PlaceObject("bed", new Vector2(1, 1)));
            var copy = new LayoutHistory();
            foreach (var c in h.Applied) copy.Execute(c);
            Assert.AreEqual(Describe(L), Describe(copy.Layout));
        }

        [Test]
        public void PreviewsShowAnEditWithoutRecordingIt()
        {
            var w = Wall(0, 0, 4, 0);
            var node = L.GetWall(w).End.Id;
            h.Preview(new MoveNode(node, new Vector2(6, 0), connect: false));
            Assert.IsTrue(h.IsPreviewing);
            Assert.AreEqual(6f, L.GetWall(w).Length, 1e-4);
            h.Preview(new MoveNode(node, new Vector2(5, 0), connect: false));
            Assert.AreEqual(5f, L.GetWall(w).Length, 1e-4, "each preview starts from the committed layout");
            Assert.AreEqual(1, h.Applied.Count());
            Assert.AreEqual(4f, h.Committed.GetWall(w).Length, 1e-4, "the committed layout ignores the preview");
            h.CancelPreview();
            Assert.AreSame(h.Layout, h.Committed);
            Assert.AreEqual(4f, L.GetWall(w).Length, 1e-4);
        }

        [Test]
        public void ExecutingEndsThePreviewAndRecordsOneStep()
        {
            var w = Wall(0, 0, 4, 0);
            var node = L.GetWall(w).End.Id;
            for (int i = 1; i <= 10; i++) h.Preview(new MoveNode(node, new Vector2(4 + i * 0.1f, 0), connect: false));
            h.Execute(new MoveNode(node, new Vector2(5, 0)));
            Assert.IsFalse(h.IsPreviewing);
            Assert.AreEqual(2, h.Applied.Count());
            h.Undo();
            Assert.AreEqual(4f, L.GetWall(w).Length, 1e-4);
        }

        [Test]
        public void ARefusedPreviewKeepsTheLastValidOne()
        {
            var w = Wall(0, 0, 6, 0);
            Door(w, 4);
            var node = L.GetWall(w).End.Id;
            h.Preview(new MoveNode(node, new Vector2(5.5f, 0), connect: false));
            Assert.Throws<LayoutException>(() => h.Preview(new MoveNode(node, new Vector2(4.2f, 0), connect: false)));
            Assert.AreEqual(5.5f, L.GetWall(w).Length, 1e-4);
        }

        // ---------- element data ----------

        [Test]
        public void GamesCanStoreDataOnWallsOpeningsAndObjects()
        {
            var w = Wall(0, 0, 4, 0);
            var d = Door(w, 1);
            var o = h.Execute(new PlaceObject("sofa", Vector2.one)).ObjectId;
            h.Execute(new SetData(w, "paint", "sage"));
            h.Execute(new SetData(d, "locked", "true"));
            h.Execute(new SetData(o, "price", "120"));
            Assert.AreEqual("sage", L.GetWall(w).Data["paint"]);
            Assert.AreEqual("true", L.GetOpening(d, out _).Data["locked"]);
            Assert.AreEqual("120", L.GetObject(o).Data["price"]);
            h.Execute(new SetData(o, "price", null));
            Assert.IsFalse(L.GetObject(o).Data.ContainsKey("price"), "null removes the key");
            h.Undo();
            Assert.AreEqual("120", L.GetObject(o).Data["price"]);
        }

        [Test]
        public void DataNeedsAnElementAndAKey()
        {
            var w = Wall(0, 0, 4, 0);
            StringAssert.Contains("wall-404", Assert.Throws<LayoutException>(() => h.Execute(new SetData("wall-404", "paint", "red"))).Message);
            Assert.Throws<LayoutException>(() => h.Execute(new SetData(w, " ", "red")));
        }

        [Test]
        public void SplittingAWallKeepsItsDataOnBothHalves()
        {
            var w = Wall(0, 0, 6, 0);
            h.Execute(new SetData(w, "paint", "sage"));
            Wall(3, 0, 3, 4);
            Assert.AreEqual(2, L.Walls.Count(x => x.Data.TryGetValue("paint", out var v) && v == "sage"));
        }

        // ---------- game rules ----------

        [Test]
        public void AGameRuleRefusesAnEditWithItsReason()
        {
            Wall(0, 0, 4, 0);
            h.Rules.Add((c, before, after) => after.Objects.Count > 1 ? "Only one object allowed" : null);
            h.Execute(new PlaceObject("sofa", Vector2.one));
            var layout = Describe(L);
            var e = Assert.Throws<LayoutException>(() => h.Execute(new PlaceObject("lamp", Vector2.one * 2)));
            Assert.AreEqual("Only one object allowed", e.Message);
            Assert.AreEqual(layout, Describe(L), "the layout is unchanged");
            Assert.AreEqual(2, h.Applied.Count(), "nothing is recorded");
            Assert.IsFalse(h.CanRedo);
        }

        [Test]
        public void GameRulesSeeTheCommandAndBothLayouts()
        {
            LayoutCommand seen = null; int wallsBefore = -1, wallsAfter = -1;
            h.Rules.Add((c, before, after) => { seen = c; wallsBefore = before.Walls.Count; wallsAfter = after.Walls.Count; return null; });
            var add = new AddWall(Vector2.zero, new Vector2(4, 0), 0.2f, 2.7f);
            h.Execute(add);
            Assert.AreSame(add, seen);
            Assert.AreEqual((0, 1), (wallsBefore, wallsAfter));
        }

        [Test]
        public void AGameRuleRefusesPreviewsAndKeepsTheLastValidOne()
        {
            var w = Wall(0, 0, 4, 0);
            var node = L.GetWall(w).End.Id;
            h.Rules.Add((c, before, after) => after.Walls.Any(x => x.Length > 5) ? "Too long" : null);
            h.Preview(new MoveNode(node, new Vector2(4.5f, 0), connect: false));
            Assert.Throws<LayoutException>(() => h.Preview(new MoveNode(node, new Vector2(6, 0), connect: false)));
            Assert.AreEqual(4.5f, L.GetWall(w).Length, 1e-4);
        }

        [Test]
        public void GameRulesNeverBlockUndoOrRedo()
        {
            Wall(0, 0, 4, 0);
            Wall(4, 0, 4, 3);
            h.Rules.Add((c, before, after) => "Building is closed");
            h.Undo();
            h.Redo();
            h.Undo();
            Assert.AreEqual(1, L.Walls.Count);
        }

        [Test]
        public void UndoDuringAPreviewDiscardsItFirst()
        {
            Wall(0, 0, 4, 0);
            var w2 = Wall(4, 0, 4, 3);
            h.Preview(new RemoveWall(w2));
            h.Undo();
            Assert.IsFalse(h.IsPreviewing);
            Assert.AreEqual(1, L.Walls.Count);
        }

        [Test]
        public void ClonesAreIndependent()
        {
            var w = Wall(0, 0, 4, 0);
            var clone = L.Clone();
            h.Execute(new MoveWall(w, new Vector2(0, 1)));
            Assert.AreEqual(0f, clone.GetWall(w).Start.Position.y);
        }
    }
}
