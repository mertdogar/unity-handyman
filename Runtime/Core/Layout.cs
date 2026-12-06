using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    public class LayoutException : Exception
    {
        public LayoutException(string message) : base(message) { }
    }

    public sealed class Node
    {
        public string Id { get; }
        public Vector2 Position { get; internal set; }
        // Where exactly two roads meet here, their handles move independently instead of staying in line.
        public bool HandlesBroken { get; internal set; }
        internal Node(string id, Vector2 position) { Id = id; Position = position; }
    }

    public enum OpeningKind { Window, Door }

    public struct OpeningShape
    {
        public float Offset, Width, Height, Sill;
        public bool HingeAtEnd, SwingFlipped;
    }

    public sealed class Opening
    {
        public string Id { get; }
        public OpeningKind Kind { get; }
        public OpeningShape Shape { get; internal set; }
        public float Bottom => Kind == OpeningKind.Door ? 0 : Shape.Sill;
        // The game's own values, set with SetData and saved with the layout.
        public IReadOnlyDictionary<string, string> Data => data;
        internal readonly Dictionary<string, string> data = new();
        internal Opening(string id, OpeningKind kind, OpeningShape shape) { Id = id; Kind = kind; Shape = shape; }
    }

    public sealed class Wall
    {
        public string Id { get; }
        public Node Start { get; internal set; }
        public Node End { get; internal set; }
        public float Thickness { get; internal set; }
        public float Height { get; internal set; }
        public string StyleId { get; internal set; }
        public IReadOnlyList<Opening> Openings => openings;
        internal readonly List<Opening> openings = new();
        // The game's own values, set with SetData and saved with the layout.
        public IReadOnlyDictionary<string, string> Data => data;
        internal readonly Dictionary<string, string> data = new();

        internal Wall(string id, Node start, Node end, float thickness, float height, string styleId)
        {
            Id = id; Start = start; End = end; Thickness = thickness; Height = height; StyleId = styleId;
        }

        public float Length => Vector2.Distance(Start.Position, End.Position);
        public Vector2 Direction => (End.Position - Start.Position).normalized;
        public float Along(Vector2 p) => Vector2.Dot(p - Start.Position, Direction);
        public float Across(Vector2 p) => Vector2.Distance(p, Start.Position + Direction * Along(p));
        public Vector2 PointAt(float along) => Start.Position + Direction * along;
        public bool Touches(Node n) => Start == n || End == n;
    }

    // A flat strip between two nodes that join only roads, bending as a cubic Bézier through each end's handle. See ADR 0002.
    public sealed class Road
    {
        const int Samples = 64;

        public string Id { get; }
        public Node Start { get; internal set; }
        public Node End { get; internal set; }
        public float Width { get; internal set; }
        public string StyleId { get; internal set; }
        // Each end's handle, from its node into the road. Zero means none: that end aims a third of the way to the other end's control point.
        public Vector2 StartHandle { get; internal set; }
        public Vector2 EndHandle { get; internal set; }

        internal Road(string id, Node start, Node end, float width, string styleId, Vector2 startHandle = default, Vector2 endHandle = default)
        {
            Id = id; Start = start; End = end; Width = width; StyleId = styleId; StartHandle = startHandle; EndHandle = endHandle;
        }

        public bool Touches(Node n) => Start == n || End == n;
        public Vector2 HandleAt(Node n) => n == Start ? StartHandle : n == End ? EndHandle : throw new LayoutException($"Road \"{Id}\" doesn't end at node \"{n.Id}\"");

        internal void SetHandle(Node n, Vector2 handle)
        {
            if (n == Start) StartHandle = handle;
            else if (n == End) EndHandle = handle;
            else throw new LayoutException($"Road \"{Id}\" doesn't end at node \"{n.Id}\"");
        }

        // The Bézier control points next to Start and End.
        public Vector2 StartControl => StartHandle != Vector2.zero ? Start.Position + StartHandle : Start.Position + ((EndHandle != Vector2.zero ? End.Position + EndHandle : End.Position) - Start.Position) / 3;
        public Vector2 EndControl => EndHandle != Vector2.zero ? End.Position + EndHandle : End.Position + ((StartHandle != Vector2.zero ? Start.Position + StartHandle : Start.Position) - End.Position) / 3;

        // t runs from 0 at Start to 1 at End.
        public Vector2 PointAt(float t)
        {
            float u = 1 - t;
            return u * u * u * Start.Position + 3 * u * u * t * StartControl + 3 * u * t * t * EndControl + t * t * t * End.Position;
        }

        // The derivative at t: the direction of travel, scaled.
        public Vector2 TangentAt(float t)
        {
            float u = 1 - t;
            return 3 * (u * u * (StartControl - Start.Position) + 2 * u * t * (EndControl - StartControl) + t * t * (End.Position - EndControl));
        }

        // The tightest radius the road bends at, sampled along it; infinity when straight.
        public float MinRadius
        {
            get
            {
                Vector2 a = Start.Position - 2 * StartControl + EndControl, b = StartControl - 2 * EndControl + End.Position;
                float min = float.PositiveInfinity;
                for (int i = 0; i <= Samples; i++)
                {
                    float t = (float)i / Samples;
                    Vector2 d = TangentAt(t), dd = 6 * ((1 - t) * a + t * b);
                    float cross = Mathf.Abs(d.x * dd.y - d.y * dd.x), speed = d.magnitude;
                    float radius = cross > 0 ? speed * speed * speed / cross : speed > 0 ? float.PositiveInfinity : 0;
                    min = Mathf.Min(min, radius);
                }
                return min;
            }
        }

        // Along the curve, sampled.
        public float Length
        {
            get
            {
                float length = 0;
                for (int i = 1; i <= Samples; i++) length += Vector2.Distance(PointAt((i - 1f) / Samples), PointAt((float)i / Samples));
                return length;
            }
        }
    }

    public sealed class PlacedObject
    {
        public string Id { get; }
        public string PlaceableId { get; }
        public Vector2 Position { get; internal set; }
        // Metres above the layout's floor plane, e.g. a monitor standing on a desk.
        public float Elevation { get; internal set; }
        // Yaw in degrees.
        public float Rotation { get; internal set; }
        // Multiplies the prefab's own scale, per axis.
        public Vector3 Scale { get; internal set; }
        // The game's own values, set with SetData and saved with the layout.
        public IReadOnlyDictionary<string, string> Data => data;
        internal readonly Dictionary<string, string> data = new();
        internal PlacedObject(string id, string placeableId, Vector2 position, float elevation, float rotation, Vector3 scale)
        {
            Id = id; PlaceableId = placeableId; Position = position; Elevation = elevation; Rotation = rotation; Scale = scale;
        }

        internal static void Check(Vector3 scale, float elevation)
        {
            if (!(scale.x > 0 && scale.y > 0 && scale.z > 0) || float.IsInfinity(scale.x) || float.IsInfinity(scale.y) || float.IsInfinity(scale.z))
                throw new LayoutException($"Scale must be positive on every axis, got {scale}");
            if (float.IsNaN(elevation) || float.IsInfinity(elevation)) throw new LayoutException("Elevation must be a finite number");
        }
    }

    // A named point inside a space. Its space is whatever the walls enclose around the point; when they no longer
    // do, the room is open but kept. Walls and rooms are separate: no wall edit removes a room.
    public sealed class Room
    {
        public const int MaxNameLength = 32;

        public string Id { get; }
        public string Name { get; internal set; }
        public Vector2 Position { get; internal set; }
        // The game's own values, set with SetData and saved with the layout.
        public IReadOnlyDictionary<string, string> Data => data;
        internal readonly Dictionary<string, string> data = new();
        internal Room(string id, string name, Vector2 position) { Id = id; Name = name; Position = position; }
    }

    // Read-only to game code; changed only through commands on a LayoutHistory.
    public sealed class Layout
    {
        public const float Epsilon = 1e-3f;
        public const float MinWallLength = 0.05f;
        public const float MinRoadLength = 0.05f;

        internal readonly List<Node> nodes = new();
        internal readonly List<Wall> walls = new();
        internal readonly List<Road> roads = new();
        internal readonly List<PlacedObject> objects = new();
        internal readonly List<Room> rooms = new();
        internal int nextId;

        public IReadOnlyList<Node> Nodes => nodes;
        public IReadOnlyList<Wall> Walls => walls;
        public IReadOnlyList<Road> Roads => roads;
        public IReadOnlyList<PlacedObject> Objects => objects;
        public IReadOnlyList<Room> Rooms => rooms;

        public Node GetNode(string id) => nodes.FirstOrDefault(n => n.Id == id) ?? throw new LayoutException($"No node \"{id}\"");
        public Wall GetWall(string id) => walls.FirstOrDefault(w => w.Id == id) ?? throw new LayoutException($"No wall \"{id}\"");
        public Road GetRoad(string id) => roads.FirstOrDefault(r => r.Id == id) ?? throw new LayoutException($"No road \"{id}\"");
        public PlacedObject GetObject(string id) => objects.FirstOrDefault(o => o.Id == id) ?? throw new LayoutException($"No placed object \"{id}\"");
        public Room GetRoom(string id) => rooms.FirstOrDefault(r => r.Id == id) ?? throw new LayoutException($"No room \"{id}\"");

        public Opening GetOpening(string id, out Wall wall)
        {
            foreach (var w in walls)
                foreach (var o in w.openings)
                    if (o.Id == id) { wall = w; return o; }
            throw new LayoutException($"No opening \"{id}\"");
        }

        public IEnumerable<Wall> WallsAt(Node n) => walls.Where(w => w.Touches(n));
        public IEnumerable<Road> RoadsAt(Node n) => roads.Where(r => r.Touches(n));

        public Node FindNode(Vector2 p, float radius, Node exclude = null) =>
            nodes.Where(n => n != exclude && Vector2.Distance(n.Position, p) <= radius)
                 .OrderBy(n => Vector2.Distance(n.Position, p)).FirstOrDefault();

        // The wall whose centerline passes within `margin` of its face, away from its ends.
        public Wall FindWallInterior(Vector2 p, float margin, out float along, Node exclude = null)
        {
            Wall best = null; along = 0; float bestD = float.MaxValue;
            foreach (var w in walls)
            {
                if (exclude != null && w.Touches(exclude)) continue;
                float t = w.Along(p), d = w.Across(p);
                if (t <= Epsilon || t >= w.Length - Epsilon || d > w.Thickness / 2 + margin || d >= bestD) continue;
                best = w; bestD = d; along = t;
            }
            return best;
        }

        public Layout Clone()
        {
            var c = new Layout { nextId = nextId };
            var map = new Dictionary<Node, Node>();
            foreach (var n in nodes) { var m = new Node(n.Id, n.Position) { HandlesBroken = n.HandlesBroken }; map[n] = m; c.nodes.Add(m); }
            foreach (var w in walls)
            {
                var cw = new Wall(w.Id, map[w.Start], map[w.End], w.Thickness, w.Height, w.StyleId);
                CopyData(w.data, cw.data);
                foreach (var o in w.openings)
                {
                    var co = new Opening(o.Id, o.Kind, o.Shape);
                    CopyData(o.data, co.data);
                    cw.openings.Add(co);
                }
                c.walls.Add(cw);
            }
            foreach (var r in roads) c.roads.Add(new Road(r.Id, map[r.Start], map[r.End], r.Width, r.StyleId, r.StartHandle, r.EndHandle));
            foreach (var o in objects)
            {
                var co = new PlacedObject(o.Id, o.PlaceableId, o.Position, o.Elevation, o.Rotation, o.Scale);
                CopyData(o.data, co.data);
                c.objects.Add(co);
            }
            foreach (var r in rooms)
            {
                var cr = new Room(r.Id, r.Name, r.Position);
                CopyData(r.data, cr.data);
                c.rooms.Add(cr);
            }
            return c;
        }

        internal static void CopyData(Dictionary<string, string> from, Dictionary<string, string> to)
        {
            foreach (var (k, v) in from) to[k] = v;
        }

        // The data of a wall, opening, placed object or room.
        internal Dictionary<string, string> DataOf(string id)
        {
            foreach (var w in walls)
            {
                if (w.Id == id) return w.data;
                foreach (var o in w.openings) if (o.Id == id) return o.data;
            }
            return objects.FirstOrDefault(o => o.Id == id)?.data ?? rooms.FirstOrDefault(r => r.Id == id)?.data
                ?? throw new LayoutException($"No wall, opening, placed object or room \"{id}\"");
        }

        // ---------- mutations used by commands ----------

        internal string NewId(string prefix) => $"{prefix}-{++nextId}";

        internal Node AddNode(Vector2 p) { var n = new Node(NewId("node"), p); nodes.Add(n); return n; }

        // The node at p: an existing node, a new node splitting a wall's interior, or a new free node.
        internal Node ResolvePoint(Vector2 p)
        {
            var n = FindNode(p, Epsilon);
            if (n != null) return n;
            var w = FindWallInterior(p, 0, out float along);
            if (w != null && w.Across(p) <= Epsilon) return SplitWall(w, along);
            return AddNode(p);
        }

        internal Node SplitWall(Wall w, float along)
        {
            foreach (var o in w.openings)
                if (o.Shape.Offset < along - Epsilon && o.Shape.Offset + o.Shape.Width > along + Epsilon)
                    throw new LayoutException($"Splitting wall \"{w.Id}\" would cut through opening \"{o.Id}\"");
            var n = AddNode(w.PointAt(along));
            var second = new Wall(NewId("wall"), n, w.End, w.Thickness, w.Height, w.StyleId);
            CopyData(w.data, second.data);
            foreach (var o in w.openings.Where(o => o.Shape.Offset >= along - Epsilon).ToList())
            {
                var s = o.Shape;
                s.Offset -= along;
                o.Shape = s;
                w.openings.Remove(o);
                second.openings.Add(o);
            }
            w.End = n;
            walls.Add(second);
            return n;
        }

        internal Wall AddWall(Node a, Node b, float thickness, float height, string styleId)
        {
            if (a == b) throw new LayoutException("A wall needs two different ends");
            if (walls.Any(w => (w.Start == a && w.End == b) || (w.Start == b && w.End == a)))
                throw new LayoutException("A wall already joins these nodes");
            var wall = new Wall(NewId("wall"), a, b, thickness, height, styleId);
            walls.Add(wall);
            return wall;
        }

        internal Road AddRoad(Node a, Node b, float width, string styleId)
        {
            if (a == b) throw new LayoutException("A road needs two different ends");
            if (roads.Any(r => (r.Start == a && r.End == b) || (r.Start == b && r.End == a)))
                throw new LayoutException("A road already joins these nodes");
            var road = new Road(NewId("road"), a, b, width, styleId);
            roads.Add(road);
            return road;
        }

        internal void MergeNode(Node from, Node into)
        {
            foreach (var w in walls) { if (w.Start == from) w.Start = into; if (w.End == from) w.End = into; }
            foreach (var r in roads) { if (r.Start == from) r.Start = into; if (r.End == from) r.End = into; }
            walls.RemoveAll(w => w.Start == w.End);
            roads.RemoveAll(r => r.Start == r.End);
            var seen = new HashSet<(Node, Node)>();
            walls.RemoveAll(w => !seen.Add(string.CompareOrdinal(w.Start.Id, w.End.Id) < 0 ? (w.Start, w.End) : (w.End, w.Start)));
            seen.Clear();
            roads.RemoveAll(r => !seen.Add(string.CompareOrdinal(r.Start.Id, r.End.Id) < 0 ? (r.Start, r.End) : (r.End, r.Start)));
            Prune();
        }

        internal void Prune() => nodes.RemoveAll(n => !walls.Any(w => w.Touches(n)) && !roads.Any(r => r.Touches(n)));

        // Null when a room may have this name, or the reason it may not. Names are unique ignoring case.
        public string CheckRoomName(string name, string roomId = null)
        {
            if (string.IsNullOrWhiteSpace(name)) return "A room needs a name";
            if (name.Length > Room.MaxNameLength) return $"A room's name can be at most {Room.MaxNameLength} characters";
            if (rooms.Any(r => r.Id != roomId && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))) return $"There is already a room named \"{name}\"";
            return null;
        }

        // Null when a room may stand at this point, or the reason it may not: the point must be in an enclosed
        // space that has a door and holds no other room.
        public string CheckRoomPosition(Vector2 position, string roomId = null)
        {
            var space = this.EnclosedSpaces().SpaceAt(position);
            if (space == null) return "A room must be in a space the walls enclose";
            if (space.Doors.Count == 0) return "A room's space needs a door";
            if (rooms.FirstOrDefault(r => r.Id != roomId && space.Contains(r.Position)) is { } other) return $"This space is already the room \"{other.Name}\"";
            return null;
        }

        // A node joins walls or roads, never both (ADR 0002).
        internal void ValidateNode(Node n)
        {
            if (WallsAt(n).Any() && RoadsAt(n).Any()) throw new LayoutException($"Node \"{n.Id}\" can't join both walls and roads");
        }

        internal void ValidateRoads(IEnumerable<Road> changed)
        {
            foreach (var r in changed)
            {
                if (r.Length < MinRoadLength) throw new LayoutException($"Road \"{r.Id}\" would be shorter than {MinRoadLength} m");
                if (r.Width <= 0) throw new LayoutException($"Road \"{r.Id}\" needs a positive width");
                if (r.MinRadius < r.Width / 2) throw new LayoutException($"Road \"{r.Id}\" would bend tighter than half its width ({r.Width / 2:0.##} m)");
            }
        }

        internal void Validate(IEnumerable<Wall> changed)
        {
            foreach (var w in changed)
            {
                if (w.Length < MinWallLength) throw new LayoutException($"Wall \"{w.Id}\" would be shorter than {MinWallLength} m");
                if (w.Thickness <= 0 || w.Height <= 0) throw new LayoutException($"Wall \"{w.Id}\" needs a positive thickness and height");
                foreach (var o in w.openings)
                    if (!LayoutGeometry.Fits(w, o.Kind, o.Shape, o.Id))
                        throw new LayoutException($"Opening \"{o.Id}\" would no longer fit in wall \"{w.Id}\"");
            }
        }
    }
}
