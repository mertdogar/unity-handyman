using UnityEngine;

namespace Handyman
{
    public static class Placement
    {
        // Snaps to the grid. An against-wall placeable near a wall sits flush against the face on the side of
        // `raw` and turns to face away from it. `free` skips both.
        public static (Vector2 position, float rotation) Place(Layout layout, Placeable p, Vector2 raw, float rotation, Vector3 scale, float grid, bool free)
        {
            if (free) return (raw, rotation);
            Vector2 snapped = new(Mathf.Round(raw.x / grid) * grid, Mathf.Round(raw.y / grid) * grid);
            if (!p.againstWall) return (snapped, rotation);

            float depth = p.size.z * scale.z;
            Wall best = null; float bestD = float.MaxValue, bestAlong = 0;
            foreach (var w in layout.Walls)
            {
                float along = w.Along(raw), d = w.Across(raw);
                if (along < 0 || along > w.Length || d > w.Thickness / 2 + depth + 0.4f || d >= bestD) continue;
                best = w; bestD = d; bestAlong = along;
            }
            if (best == null) return (snapped, rotation);

            Vector2 dir = best.Direction, perp = new(-dir.y, dir.x);
            Vector2 normal = perp * (Vector2.Dot(raw - best.Start.Position, perp) >= 0 ? 1 : -1);
            float half = p.size.x * scale.x / 2;
            float at = Mathf.Round(bestAlong / grid) * grid;
            if (best.Length > half * 2) at = Mathf.Clamp(at, half, best.Length - half);
            var pos = best.PointAt(at) + normal * (best.Thickness / 2 + depth / 2 + 0.01f);
            return (pos, Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg);
        }
    }
}
