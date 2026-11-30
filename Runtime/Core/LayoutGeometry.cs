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
