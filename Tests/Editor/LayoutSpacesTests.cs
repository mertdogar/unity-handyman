using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    // The same cases as the Super Squad server's spaces.test.ts, so both give the same answers.
    public class LayoutSpacesTests
    {
        static readonly Dictionary<string, Vector2> Square = new() { ["a"] = new(0, 0), ["b"] = new(4, 0), ["c"] = new(4, 4), ["d"] = new(0, 4) };

        // Walls as "start-end"; doors and windows as "wall/opening".
        static Layout Plan(Dictionary<string, Vector2> nodes, string[] walls, string[] doors = null, string[] windows = null)
        {
            var layout = new Layout();
            foreach (var (id, p) in nodes.Select(p => (p.Key, p.Value))) layout.nodes.Add(new Node(id, p));
            foreach (var w in walls)
            {
                var ends = w.Split('-');
                layout.walls.Add(new Wall(w, layout.GetNode(ends[0]), layout.GetNode(ends[1]), 0.2f, 2.6f, null));
            }
            void Open(string[] list, OpeningKind kind)
            {
                foreach (var o in list ?? new string[0])
                {
                    var parts = o.Split('/');
                    layout.GetWall(parts[0]).openings.Add(new Opening(parts[1], kind, new OpeningShape { Offset = 0.5f, Width = 0.9f, Height = 2.1f }));
                }
            }
            Open(doors, OpeningKind.Door);
            Open(windows, OpeningKind.Window);
            return layout;
        }

        static Dictionary<string, Vector2> With(Dictionary<string, Vector2> nodes, params (string, float, float)[] more)
        {
            var d = new Dictionary<string, Vector2>(nodes);
            foreach (var (id, x, y) in more) d[id] = new Vector2(x, y);
            return d;
        }

        static Layout SquarePlan(string[] doors = null, string[] windows = null) => Plan(Square, new[] { "a-b", "b-c", "c-d", "d-a" }, doors, windows);

        static float Area(IReadOnlyList<Vector2> ring)
        {
            float sum = 0;
            for (int i = 0; i < ring.Count; i++) { Vector2 p = ring[i], q = ring[(i + 1) % ring.Count]; sum += (p.x * q.y - q.x * p.y) / 2; }
            return sum;
        }

        static string[] Doors(Space s) => s.Doors.Select(d => d.ToString()).ToArray();

        [Test]
        public void AClosedSquareIsOneSpaceOutlinedAlongTheWalls()
        {
            var spaces = SquarePlan().EnclosedSpaces();
            Assert.AreEqual(1, spaces.Count);
            Assert.AreEqual(4, spaces[0].Outline.Count);
            Assert.AreEqual(16, Area(spaces[0].Outline), 1e-4);
            Assert.IsEmpty(spaces[0].Holes);
            Assert.IsEmpty(spaces[0].Doors);
        }

        [Test]
        public void WindowsAndDoorsKeepTheSquareOneSpaceAndOnlyDoorsAreListed()
        {
            var spaces = SquarePlan(doors: new[] { "c-d/d1" }, windows: new[] { "a-b/w1" }).EnclosedSpaces();
            Assert.AreEqual(1, spaces.Count);
            CollectionAssert.AreEqual(new[] { "c-d/d1" }, Doors(spaces[0]));
        }

        [Test]
        public void ASquareWithAMissingWallEnclosesNothingAndShowsItsOpenEnds()
        {
            var layout = Plan(Square, new[] { "a-b", "b-c", "c-d" });
            Assert.IsEmpty(layout.EnclosedSpaces());
            CollectionAssert.AreEqual(new[] { "a", "d" }, layout.OpenEnds().Select(n => n.Id));
            Assert.IsEmpty(SquarePlan().OpenEnds());
        }

        [Test]
        public void TwoRoomsSharingAWallBothListItsDoor()
        {
            var layout = Plan(
                new() { ["a"] = new(0, 0), ["b"] = new(4, 0), ["c"] = new(8, 0), ["d"] = new(8, 4), ["e"] = new(4, 4), ["f"] = new(0, 4) },
                new[] { "a-b", "b-c", "c-d", "d-e", "e-f", "f-a", "b-e" },
                doors: new[] { "b-e/d1", "c-d/d2" });
            var spaces = layout.EnclosedSpaces();
            Assert.AreEqual(2, spaces.Count);
            var left = spaces.SpaceAt(new Vector2(2, 2));
            var right = spaces.SpaceAt(new Vector2(6, 2));
            Assert.AreNotSame(left, right);
            CollectionAssert.AreEqual(new[] { "b-e/d1" }, Doors(left));
            CollectionAssert.AreEqual(new[] { "b-e/d1", "c-d/d2" }, Doors(right));
        }

        [Test]
        public void WallsAtAnglesEncloseATriangleAndAPentagon()
        {
            var layout = Plan(
                new() { ["a"] = new(0, 0), ["b"] = new(5, 1), ["c"] = new(2, 6), ["p"] = new(20, 0), ["q"] = new(23, 2), ["r"] = new(22, 5), ["s"] = new(18, 5), ["t"] = new(17, 2) },
                new[] { "a-b", "b-c", "c-a", "p-q", "q-r", "r-s", "s-t", "t-p" });
            var spaces = layout.EnclosedSpaces();
            Assert.AreEqual(2, spaces.Count);
            var areas = spaces.Select(s => Area(s.Outline)).OrderBy(a => a).ToArray();
            Assert.AreEqual(14, areas[0], 1e-4);
            Assert.AreEqual(21, areas[1], 1e-4);
            Assert.NotNull(spaces.SpaceAt(new Vector2(2.3f, 2.3f)));
            Assert.IsNull(spaces.SpaceAt(new Vector2(4, 4)));
            Assert.NotNull(spaces.SpaceAt(new Vector2(20, 3)));
        }

        [Test]
        public void ADeadEndWallNeitherSplitsTheSpaceNorListsItsDoor()
        {
            var layout = Plan(With(Square, ("m", 2, 0), ("n", 2, 2)), new[] { "a-m", "m-b", "b-c", "c-d", "d-a", "m-n" }, doors: new[] { "m-n/d1" });
            var spaces = layout.EnclosedSpaces();
            Assert.AreEqual(1, spaces.Count);
            Assert.AreEqual(16, Area(spaces[0].Outline), 1e-4);
            Assert.IsEmpty(spaces[0].Doors);
            foreach (var p in new Vector2[] { new(1, 1), new(3, 1), new(2, 3), new(1.9f, 1), new(2.1f, 1) })
                Assert.AreSame(spaces[0], spaces.SpaceAt(p), p.ToString());
            CollectionAssert.AreEqual(new[] { "n" }, layout.OpenEnds().Select(n => n.Id));
        }

        [Test]
        public void ACourtyardIsItsOwnSpaceAndAHoleOfTheSpaceAroundIt()
        {
            var layout = Plan(
                new() { ["a"] = new(0, 0), ["b"] = new(10, 0), ["c"] = new(10, 10), ["d"] = new(0, 10), ["e"] = new(4, 4), ["f"] = new(6, 4), ["g"] = new(6, 6), ["h"] = new(4, 6) },
                new[] { "a-b", "b-c", "c-d", "d-a", "e-f", "f-g", "g-h", "h-e" },
                doors: new[] { "e-f/d1" });
            var spaces = layout.EnclosedSpaces();
            Assert.AreEqual(2, spaces.Count);
            var outer = spaces.SpaceAt(new Vector2(2, 2));
            var court = spaces.SpaceAt(new Vector2(5, 5));
            Assert.AreNotSame(outer, court);
            Assert.AreEqual(1, outer.Holes.Count);
            Assert.AreEqual(-4, Area(outer.Holes[0]), 1e-4);
            Assert.IsEmpty(court.Holes);
            CollectionAssert.AreEqual(new[] { "e-f/d1" }, Doors(outer));
            CollectionAssert.AreEqual(new[] { "e-f/d1" }, Doors(court));
            Assert.IsNull(spaces.SpaceAt(new Vector2(11, 5)));
        }

        [Test]
        public void AnIslandOfWallsThatEnclosesNothingIsNoHole()
        {
            var layout = Plan(With(Square, ("e", 1, 1), ("f", 2, 1), ("g", 2, 2)), new[] { "a-b", "b-c", "c-d", "d-a", "e-f", "f-g" });
            var spaces = layout.EnclosedSpaces();
            Assert.AreEqual(1, spaces.Count);
            Assert.IsEmpty(spaces[0].Holes);
            Assert.AreSame(spaces[0], spaces.SpaceAt(new Vector2(1.5f, 1.2f)));
        }

        [Test]
        public void ZeroLengthAndDuplicateWallsAndLoneNodesAreHandled()
        {
            var layout = Plan(With(Square, ("z", 4, 0), ("lone", 9, 9)), new[] { "a-b", "b-c", "c-d", "d-a", "b-z" });
            layout.walls.Add(new Wall("twin", layout.GetNode("c"), layout.GetNode("d"), 0.2f, 2.6f, null));
            layout.GetWall("twin").openings.Add(new Opening("d1", OpeningKind.Door, new OpeningShape { Offset = 0.5f, Width = 0.9f, Height = 2.1f }));
            var spaces = layout.EnclosedSpaces();
            Assert.AreEqual(1, spaces.Count);
            Assert.AreEqual(4, spaces[0].Outline.Count);
            CollectionAssert.AreEqual(new[] { "twin/d1" }, Doors(spaces[0]));
        }

        [Test]
        public void AWallWhoseNodeIsMissingIsRefused()
        {
            var layout = SquarePlan();
            layout.walls.Add(new Wall("b-x", layout.GetNode("b"), new Node("x", new Vector2(9, 0)), 0.2f, 2.6f, null));
            var e = Assert.Throws<LayoutException>(() => layout.EnclosedSpaces());
            StringAssert.Contains("b-x", e.Message);
        }

        [Test]
        public void WallOrderDoesNotChangeTheSpaces()
        {
            var walls = new[] { "a-b", "b-c", "c-d", "d-a", "b-e", "e-f", "f-c" };
            var nodes = With(Square, ("e", 8, 0), ("f", 8, 4));
            string Text(Layout l) => string.Join(";", l.EnclosedSpaces().Select(s =>
                string.Join(" ", s.Outline) + "|" + string.Join(" ", s.Holes.Select(h => string.Join(" ", h))) + "|" + string.Join(" ", Doors(s))));
            Assert.AreEqual(Text(Plan(nodes, walls)), Text(Plan(nodes, walls.Reverse().ToArray())));
        }

        static IReadOnlyList<Space> LShape() => Plan(
            new() { ["a"] = new(0, 0), ["b"] = new(6, 0), ["c"] = new(6, 2), ["d"] = new(2, 2), ["e"] = new(2, 6), ["f"] = new(0, 6) },
            new[] { "a-b", "b-c", "c-d", "d-e", "e-f", "f-a" }).EnclosedSpaces();

        [Test]
        public void AnLHoldsPointsInsideAndNoneInItsNotchOrOutside()
        {
            var spaces = LShape();
            Assert.AreEqual(1, spaces.Count);
            Assert.AreEqual(20, Area(spaces[0].Outline), 1e-4);
            Assert.AreSame(spaces[0], spaces.SpaceAt(new Vector2(1, 5)));
            Assert.AreSame(spaces[0], spaces.SpaceAt(new Vector2(5, 1)));
            Assert.AreSame(spaces[0], spaces.SpaceAt(new Vector2(1, 1)));
            Assert.IsNull(spaces.SpaceAt(new Vector2(4, 4)));
            Assert.IsNull(spaces.SpaceAt(new Vector2(-1, 1)));
        }

        [Test]
        public void APointOnEachSideOfAWallLandsInTheRightSpaceOrNone()
        {
            var spaces = LShape();
            Assert.AreSame(spaces[0], spaces.SpaceAt(new Vector2(3, 1.95f)));
            Assert.IsNull(spaces.SpaceAt(new Vector2(3, 2.05f)));
            Assert.AreSame(spaces[0], spaces.SpaceAt(new Vector2(0.05f, 3)));
            Assert.IsNull(spaces.SpaceAt(new Vector2(-0.05f, 3)));
        }
    }
}
