using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    public static class LayoutGeometry
    {
        // A wall end at a junction is pushed out by half the thickest non-collinear wall there,
        // so L corners and T junctions close without a notch.
        public static float EndExtension(Layout layout, Wall wall, Node end)
        {
            float e = 0;
            var d = wall.Direction;
            foreach (var other in layout.WallsAt(end))
            {
                if (other == wall || Mathf.Abs(Vector2.Dot(d, other.Direction)) > 0.98f) continue;
                e = Mathf.Max(e, other.Thickness / 2);
            }
            return e;
        }

        // A road's centre line as its mesh is built: points with their left normals and distances along it.
        public static List<(Vector2 p, Vector2 left, float s)> Centreline(Road r)
        {
            var line = new List<(Vector2 p, Vector2 left, float s)>();
            int steps = Mathf.Clamp(Mathf.CeilToInt(r.Length * 2), 1, 512);
            for (int i = 0; i <= steps; i++)
            {
                float u = (float)i / steps;
                var p = r.PointAt(u);
                line.Add((p, Vector2.Perpendicular(r.TangentAt(u).normalized), i == 0 ? 0 : line[i - 1].s + Vector2.Distance(line[i - 1].p, p)));
            }
            return line;
        }

        // The point and left normal `s` metres along a centre line.
        public static (Vector2 p, Vector2 left) At(List<(Vector2 p, Vector2 left, float s)> line, float s)
        {
            int i = 0;
            while (i + 2 < line.Count && line[i + 1].s < s) i++;
            var (p, n, s0) = line[i];
            var (q, nq, s1) = line[i + 1];
            float k = Mathf.InverseLerp(s0, s1, s);
            return (Vector2.Lerp(p, q, k), Vector2.Lerp(n, nq, k).normalized);
        }

        // Where roads meet at a node at an angle (three or more, or two not running straight through), each road's
        // surface stops short of the node and the junction surface fills the gap.
        struct Arm { public Road road; public Vector2 dir, left; public float half, trim; }

        // The roads at a junction in counter-clockwise order, each with how far back from the node its surface stops;
        // empty where no junction is built.
        static List<Arm> Arms(Layout layout, Node n, out List<(bool front, float a, float b)> gaps)
        {
            gaps = new List<(bool, float, float)>();
            var arms = layout.RoadsAt(n).Select(r =>
            {
                var d = (r.Start == n ? r.TangentAt(0) : -r.TangentAt(1)).normalized;
                return new Arm { road = r, dir = d, left = Vector2.Perpendicular(d), half = r.Width / 2 };
            }).OrderBy(a => Mathf.Atan2(a.dir.y, a.dir.x)).ToList();
            if (arms.Count < 2 || (arms.Count == 2 && Vector2.Dot(arms[0].dir, arms[1].dir) < -0.9999f)) return new List<Arm>();
            // Between each arm and the next, where the first's left edge meets the next's right edge, a and b along each.
            for (int i = 0; i < arms.Count; i++)
            {
                Arm x = arms[i], y = arms[(i + 1) % arms.Count];
                float den = x.dir.x * y.dir.y - x.dir.y * y.dir.x;
                Vector2 q = -y.left * y.half - x.left * x.half;
                float a = (q.x * y.dir.y - q.y * y.dir.x) / den, b = (q.x * x.dir.y - q.y * x.dir.x) / den;
                gaps.Add((den > 1e-4f && a >= 0 && b >= 0, a, b));
            }
            for (int i = 0; i < arms.Count; i++)
            {
                var arm = arms[i];
                var (front, _, b) = gaps[(i + arms.Count - 1) % arms.Count];
                var (front2, a, _) = gaps[i];
                arm.trim = Mathf.Min(Mathf.Max(front ? b : 0, front2 ? a : 0), arm.road.Length / 2);
                arms[i] = arm;
            }
            return arms;
        }

        // How far back from `end` a road's surface stops for the junction there; 0 where there is none.
        public static float Trim(Layout layout, Road road, Node end) =>
            Arms(layout, end, out _).FirstOrDefault(a => a.road == road).trim;

        // The outline of the flat junction surface at a node, counter-clockwise around it: each road's cut edge, and
        // between neighbours the corner where their edges meet. Empty where no junction is built.
        public static List<Vector2> Junction(Layout layout, Node n)
        {
            var arms = Arms(layout, n, out var gaps);
            var outline = new List<Vector2>();
            void Add(Vector2 p) { if (outline.Count == 0 || Vector2.Distance(outline[^1], p) > 1e-4f) outline.Add(p); }
            for (int i = 0; i < arms.Count; i++)
            {
                Arm x = arms[i], y = arms[(i + 1) % arms.Count];
                var line = Centreline(x.road);
                bool atStart = x.road.Start == n;
                var (p, left) = At(line, atStart ? x.trim : line[^1].s - x.trim);
                Vector2 right = p + left * (-x.road.Width / 2), leftEdge = p + left * (x.road.Width / 2);
                Add(atStart ? right : leftEdge);
                Add(atStart ? leftEdge : right);
                var (front, a, b) = gaps[i];
                if (front && a <= x.trim && b <= y.trim) Add(n.Position + x.left * x.half + x.dir * a);
                else if (x.dir.x * y.dir.y - x.dir.y * y.dir.x <= 1e-4f)
                {
                    Add(n.Position + x.left * x.half);
                    Add(n.Position - y.left * y.half);
                }
            }
            if (outline.Count > 1 && Vector2.Distance(outline[0], outline[^1]) <= 1e-4f) outline.RemoveAt(outline.Count - 1);
            return outline;
        }

        // A track's lap: the length of its route's roads; null when the track is open.
        public static float? LapLength(this Layout layout, Track track) => layout.Loop(track)?.Sum(l => l.road.Length);

        // How far the point on the track nearest `point` is from its start line, in its direction of travel, from 0 up to
        // the lap length; null when the track is open or the point is more than `margin` beyond the edge of its roads.
        public static float? DistanceAlong(this Layout layout, Track track, Vector2 point, float margin = 0) =>
            layout.Loop(track) is { } loop && RouteDistance(loop, point, margin) is { } s ? Mathf.Repeat(s - track.StartLine, loop.Sum(l => l.road.Length)) : null;

        // Metres along the route from where its first road is driven from to the point on it nearest `point`, or null.
        internal static float? RouteDistance(IReadOnlyList<(Road road, bool forward)> loop, Vector2 point, float margin)
        {
            float? best = null;
            float bestD = float.MaxValue, before = 0;
            foreach (var (r, forward) in loop)
            {
                float t = r.Nearest(point), d = Vector2.Distance(point, r.PointAt(t)), length = r.Length;
                if (d <= r.Width / 2 + margin && d < bestD) { bestD = d; best = before + (forward ? r.LengthTo(t) : length - r.LengthTo(t)); }
                before += length;
            }
            return best;
        }

        // The road, point and direction of travel `distance` metres along the track from its start line, wrapping at the
        // lap length; null when the track is open.
        public static (Road road, Vector2 point, Vector2 forward)? PointAlong(this Layout layout, Track track, float distance)
        {
            var loop = layout.Loop(track);
            if (loop == null) return null;
            float s = Mathf.Repeat(track.StartLine + distance, loop.Sum(l => l.road.Length));
            for (int i = 0; i < loop.Count; i++)
            {
                var (r, forward) = loop[i];
                float length = r.Length;
                if (s > length && i < loop.Count - 1) { s -= length; continue; }
                float t = r.TAt(forward ? s : length - s);
                var dir = r.TangentAt(t).normalized;
                return (r, r.PointAt(t), forward ? dir : -dir);
            }
            return null;
        }

        public static bool Fits(Wall wall, OpeningKind kind, OpeningShape s, string ignoreId = null)
        {
            float bottom = kind == OpeningKind.Door ? 0 : s.Sill;
            if (s.Width <= 0 || s.Height <= 0 || s.Offset < -Layout.Epsilon || bottom < 0) return false;
            if (s.Offset + s.Width > wall.Length + Layout.Epsilon || bottom + s.Height > wall.Height + Layout.Epsilon) return false;
            foreach (var o in wall.Openings)
            {
                if (o.Id == ignoreId) continue;
                bool along = s.Offset < o.Shape.Offset + o.Shape.Width && s.Offset + s.Width > o.Shape.Offset;
                bool up = bottom < o.Bottom + o.Shape.Height && bottom + s.Height > o.Bottom;
                if (along && up) return false;
            }
            return true;
        }

        // The solid parts of a wall face in its (along, up) plane: the full face, including junction
        // extensions, minus every opening. x runs from the start node, y up from the floor.
        public static List<Rect> SolidPieces(Layout layout, Wall wall)
        {
            float e0 = EndExtension(layout, wall, wall.Start), e1 = EndExtension(layout, wall, wall.End);
            var pieces = new List<Rect> { new(-e0, 0, wall.Length + e0 + e1, wall.Height) };
            foreach (var o in wall.Openings)
            {
                var hole = new Rect(o.Shape.Offset, o.Bottom, o.Shape.Width, o.Shape.Height);
                pieces = pieces.SelectMany(p => Subtract(p, hole)).ToList();
            }
            return pieces;
        }

        public static IEnumerable<Rect> Subtract(Rect r, Rect hole)
        {
            float x = Mathf.Max(r.xMin, hole.xMin), y = Mathf.Max(r.yMin, hole.yMin);
            float w = Mathf.Min(r.xMax, hole.xMax) - x, h = Mathf.Min(r.yMax, hole.yMax) - y;
            if (w <= 0 || h <= 0) { yield return r; yield break; }
            var parts = new[]
            {
                new Rect(r.x, r.y, r.width, y - r.y),
                new Rect(r.x, y + h, r.width, r.yMax - y - h),
                new Rect(r.x, y, x - r.x, h),
                new Rect(x + w, y, r.xMax - x - w, h),
            };
            foreach (var p in parts) if (p.width > 1e-4f && p.height > 1e-4f) yield return p;
        }
    }
}
