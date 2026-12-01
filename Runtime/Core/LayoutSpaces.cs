using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    public readonly struct SpaceDoor
    {
        public readonly string WallId, OpeningId;
        public SpaceDoor(string wallId, string openingId) { WallId = wallId; OpeningId = openingId; }
        public override string ToString() => $"{WallId}/{OpeningId}";
    }

    // Rings along the walls' centre lines: the outline's signed area is positive, each hole's negative.
    public sealed class Space
    {
        public IReadOnlyList<Vector2> Outline { get; }
        public IReadOnlyList<IReadOnlyList<Vector2>> Holes { get; }
        // Doors in walls between this space and something else, ordered by wall id then opening id.
        public IReadOnlyList<SpaceDoor> Doors { get; }

        internal Space(IReadOnlyList<Vector2> outline, IReadOnlyList<IReadOnlyList<Vector2>> holes, IReadOnlyList<SpaceDoor> doors)
        {
            Outline = outline; Holes = holes; Doors = doors;
        }

        // A point in a hole belongs to whatever space fills it, if any.
        public bool Contains(Vector2 point) => LayoutSpaces.Encloses(Outline, point) && !Holes.Any(h => LayoutSpaces.Encloses(h, point));
    }

    // Kept in step with the Super Squad server's spaces.ts, which judges rooms: change both together.
    public static class LayoutSpaces
    {
        const double Epsilon = 1e-6;

        sealed class HalfEdge
        {
            public string from, to;
            public List<Wall> walls;
            public double angle;
            public int face = -1;
            public HalfEdge twin;
        }

        // The spaces the walls enclose, in an order that depends only on ids. A wall that dead-ends inside a space
        // stays in its outline, walked out and back, which changes neither its area nor which points it holds.
        public static IReadOnlyList<Space> EnclosedSpaces(this Layout layout)
        {
            var nodes = layout.Nodes.ToDictionary(n => n.Id);
            var edges = new Dictionary<(string, string), (string a, string b, List<Wall> walls)>();
            var order = new List<(string, string)>();
            foreach (var w in layout.Walls.OrderBy(w => w.Id, StringComparer.Ordinal))
            {
                if (!nodes.TryGetValue(w.Start.Id, out var a) || !nodes.TryGetValue(w.End.Id, out var b))
                    throw new LayoutException($"Wall \"{w.Id}\" ends at a node the layout does not have");
                if (Vector2.Distance(a.Position, b.Position) < Epsilon) continue;
                var key = string.CompareOrdinal(a.Id, b.Id) < 0 ? (a.Id, b.Id) : (b.Id, a.Id);
                if (edges.TryGetValue(key, out var e)) e.walls.Add(w);
                else { edges[key] = (a.Id, b.Id, new List<Wall> { w }); order.Add(key); }
            }

            var outgoing = new Dictionary<string, List<HalfEdge>>();
            var all = new List<HalfEdge>();
            HalfEdge Half(string from, string to, List<Wall> walls)
            {
                Vector2 p = nodes[from].Position, q = nodes[to].Position;
                var h = new HalfEdge { from = from, to = to, walls = walls, angle = Math.Atan2((double)q.y - p.y, (double)q.x - p.x) };
                if (!outgoing.TryGetValue(from, out var list)) outgoing[from] = list = new List<HalfEdge>();
                list.Add(h);
                all.Add(h);
                return h;
            }
            foreach (var key in order)
            {
                var (a, b, walls) = edges[key];
                var ab = Half(a, b, walls);
                var ba = Half(b, a, walls);
                ab.twin = ba; ba.twin = ab;
            }
            foreach (var list in outgoing.Values) list.Sort((p, q) => p.angle.CompareTo(q.angle));
            all.Sort((p, q) => string.CompareOrdinal(p.from, q.from) is var c && c != 0 ? c : string.CompareOrdinal(p.to, q.to));

            var faces = new List<List<HalfEdge>>();
            foreach (var first in all)
            {
                if (first.face >= 0) continue;
                var face = new List<HalfEdge>();
                for (var h = first; h.face < 0;)
                {
                    h.face = faces.Count;
                    face.Add(h);
                    var around = outgoing[h.to];
                    h = around[(around.IndexOf(h.twin) - 1 + around.Count) % around.Count];
                }
                faces.Add(face);
            }

            var component = new Dictionary<string, string>();
            string Root(string n) => component.TryGetValue(n, out var up) && up != n ? Root(up) : n;
            foreach (var key in order) { var (a, b, _) = edges[key]; component[Root(a)] = Root(b); }

            List<Vector2> Ring(List<HalfEdge> face) => face.Select(h => nodes[h.from].Position).ToList();
            IEnumerable<SpaceDoor> DoorsOf(List<HalfEdge> face) =>
                face.Where(h => h.twin.face != h.face)
                    .SelectMany(h => h.walls.SelectMany(w => w.Openings.Where(o => o.Kind == OpeningKind.Door).Select(o => new SpaceDoor(w.Id, o.Id))));

            var spaces = faces.Select(f => (face: f, ring: Ring(f), area: SignedArea(Ring(f)), holes: new List<List<HalfEdge>>()))
                              .Where(s => s.area > Epsilon).ToList();
            foreach (var face in faces)
            {
                var points = Ring(face);
                if (SignedArea(points) > -Epsilon) continue;
                var own = Root(face[0].from);
                var holder = spaces.Where(s => Root(s.face[0].from) != own && Encloses(s.ring, points[0]))
                                   .OrderBy(s => s.area).Select(s => s.holes).FirstOrDefault();
                holder?.Add(face);
            }

            return spaces.Select(s => new Space(
                s.ring,
                s.holes.Select(h => (IReadOnlyList<Vector2>)Ring(h)).ToList(),
                s.holes.Prepend(s.face).SelectMany(DoorsOf)
                       .OrderBy(d => d.WallId, StringComparer.Ordinal).ThenBy(d => d.OpeningId, StringComparer.Ordinal).ToList()
            )).ToList();
        }

        // The space that holds the point, or null.
        public static Space SpaceAt(this IReadOnlyList<Space> spaces, Vector2 point) => spaces.FirstOrDefault(s => s.Contains(point));

        // The space around the room's point, or null when the walls no longer enclose it: the room is open.
        public static Space SpaceOf(this Layout layout, Room room) => layout.EnclosedSpaces().SpaceAt(room.Position);

        // Nodes that end exactly one wall: where a gap keeps walls from enclosing a space.
        public static IReadOnlyList<Node> OpenEnds(this Layout layout) =>
            layout.Nodes.Where(n => layout.WallsAt(n).Count() == 1).OrderBy(n => n.Id, StringComparer.Ordinal).ToList();

        static double SignedArea(IReadOnlyList<Vector2> points)
        {
            double sum = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 p = points[i], q = points[(i + 1) % points.Count];
                sum += (double)p.x * q.y - (double)q.x * p.y;
            }
            return sum / 2;
        }

        internal static bool Encloses(IReadOnlyList<Vector2> ring, Vector2 point)
        {
            bool inside = false;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 p = ring[i], q = ring[(i + 1) % ring.Count];
                if (p.y > point.y != q.y > point.y && point.x < p.x + (point.y - (double)p.y) * (q.x - p.x) / (q.y - p.y)) inside = !inside;
            }
            return inside;
        }
    }
}
