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

        // The t of the point on the curve nearest p.
        public float Nearest(Vector2 p)
        {
            float best = 0, bestD = float.MaxValue;
            for (int i = 0; i <= Samples; i++)
            {
                float t = (float)i / Samples, d = (PointAt(t) - p).sqrMagnitude;
                if (d < bestD) { best = t; bestD = d; }
            }
            float lo = Mathf.Max(0, best - 1f / Samples), hi = Mathf.Min(1, best + 1f / Samples);
            for (int i = 0; i < 40; i++)
            {
                float a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3;
                if ((PointAt(a) - p).sqrMagnitude < (PointAt(b) - p).sqrMagnitude) hi = b; else lo = a;
            }
            return (lo + hi) / 2;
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
        public float Length => LengthTo(1);

        // Along the curve from Start to t, sampled.
        public float LengthTo(float t)
        {
            float length = 0;
            for (int i = 1; i <= Samples; i++)
            {
                float a = (i - 1f) / Samples, b = (float)i / Samples;
                if (b >= t) return length + Vector2.Distance(PointAt(a), PointAt(Mathf.Max(a, t)));
                length += Vector2.Distance(PointAt(a), PointAt(b));
            }
            return length;
        }

        // The t `length` metres along the curve from Start, clamped to its ends.
        public float TAt(float length)
        {
            for (int i = 1; i <= Samples; i++)
            {
                float a = (i - 1f) / Samples, b = (float)i / Samples, step = Vector2.Distance(PointAt(a), PointAt(b));
                if (length <= step || i == Samples) return Mathf.Lerp(a, b, step > 0 ? Mathf.Clamp01(length / step) : 0);
                length -= step;
            }
            return 1;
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

    // A named closed loop of roads, driven in its route's order. When the roads stop forming that loop the track is
    // open but kept, like a room: no road edit removes a track. See ADR 0003.
    public sealed class Track
    {
        public const int MaxNameLength = 32;

        public string Id { get; }
        public string Name { get; internal set; }
        // Road ids in driving order. A split road's halves both take its place; a removed road's id stays, leaving the track open.
        public IReadOnlyList<string> Route => route;
        internal readonly List<string> route;
        // Metres along the route from where its first road is driven from, so splitting that road leaves it in place.
        public float StartLine { get; internal set; }
        internal Track(string id, string name, IEnumerable<string> route, float startLine) { Id = id; Name = name; this.route = route.ToList(); StartLine = startLine; }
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
        internal readonly List<Track> tracks = new();
        internal int nextId;

        public IReadOnlyList<Node> Nodes => nodes;
        public IReadOnlyList<Wall> Walls => walls;
        public IReadOnlyList<Road> Roads => roads;
        public IReadOnlyList<PlacedObject> Objects => objects;
        public IReadOnlyList<Room> Rooms => rooms;
        public IReadOnlyList<Track> Tracks => tracks;

        public Node GetNode(string id) => nodes.FirstOrDefault(n => n.Id == id) ?? throw new LayoutException($"No node \"{id}\"");
        public Wall GetWall(string id) => walls.FirstOrDefault(w => w.Id == id) ?? throw new LayoutException($"No wall \"{id}\"");
        public Road GetRoad(string id) => roads.FirstOrDefault(r => r.Id == id) ?? throw new LayoutException($"No road \"{id}\"");
        public PlacedObject GetObject(string id) => objects.FirstOrDefault(o => o.Id == id) ?? throw new LayoutException($"No placed object \"{id}\"");
        public Room GetRoom(string id) => rooms.FirstOrDefault(r => r.Id == id) ?? throw new LayoutException($"No room \"{id}\"");
        public Track GetTrack(string id) => tracks.FirstOrDefault(t => t.Id == id) ?? throw new LayoutException($"No track \"{id}\"");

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

        // The road whose surface passes within `margin` of p, away from its ends; t is the nearest point on its curve.
        public Road FindRoadInterior(Vector2 p, float margin, out float t, Node exclude = null)
        {
            Road best = null; t = 0; float bestD = float.MaxValue;
            foreach (var r in roads)
            {
                if (exclude != null && r.Touches(exclude)) continue;
                float u = r.Nearest(p);
                var q = r.PointAt(u);
                float d = Vector2.Distance(p, q);
                if (Vector2.Distance(q, r.Start.Position) <= Epsilon || Vector2.Distance(q, r.End.Position) <= Epsilon || d > r.Width / 2 + margin || d >= bestD) continue;
                best = r; bestD = d; t = u;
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
            foreach (var t in tracks) c.tracks.Add(new Track(t.Id, t.Name, t.route, t.StartLine));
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

        // The node at p: an existing node, a new node splitting a wall's (or for a road, a road's) interior, or a new free node.
        internal Node ResolvePoint(Vector2 p, bool road = false)
        {
            var n = FindNode(p, Epsilon);
            if (n != null) return n;
            if (road) return SplitRoadAt(p) ?? AddNode(p);
            var w = FindWallInterior(p, 0, out float along);
            if (w != null && w.Across(p) <= Epsilon) return SplitWall(w, along);
            return AddNode(p);
        }

        // A new node splitting the road whose curve passes through p, or null.
        internal Node SplitRoadAt(Vector2 p, Node exclude = null)
        {
            var r = FindRoadInterior(p, 0, out float t, exclude);
            return r != null && Vector2.Distance(r.PointAt(t), p) <= Epsilon ? SplitRoad(r, t) : null;
        }

        // Both halves keep the curve exactly (de Casteljau at t), the width and the style. A straight road's halves stay straight.
        internal Node SplitRoad(Road r, float t)
        {
            Vector2 p0 = r.Start.Position, p3 = r.End.Position;
            Vector2 a = Vector2.Lerp(p0, r.StartControl, t), b = Vector2.Lerp(r.StartControl, r.EndControl, t), c = Vector2.Lerp(r.EndControl, p3, t);
            Vector2 ab = Vector2.Lerp(a, b, t), bc = Vector2.Lerp(b, c, t);
            var n = AddNode(Vector2.Lerp(ab, bc, t));
            bool straight = r.StartHandle == Vector2.zero && r.EndHandle == Vector2.zero;
            var second = new Road(NewId("road"), n, r.End, r.Width, r.StyleId, straight ? default : bc - n.Position, straight ? default : c - p3);
            foreach (var track in tracks)
            {
                int i = track.route.IndexOf(r.Id);
                if (i < 0) continue;
                // Driven End to Start when the road before it in the route meets its End, or the road after it its Start.
                Road Neighbour(int j) => roads.FirstOrDefault(x => x != r && x.Id == track.route[(j + track.route.Count) % track.route.Count]);
                bool backward = Neighbour(i - 1)?.Touches(r.End) == true || Neighbour(i + 1)?.Touches(r.Start) == true;
                track.route.Insert(backward ? i : i + 1, second.Id);
            }
            if (!straight) { r.StartHandle = a - p0; r.EndHandle = ab - n.Position; }
            r.End = n;
            roads.Add(second);
            return n;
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

        // Null when a track may have this name, or the reason it may not. Names are unique ignoring case.
        public string CheckTrackName(string name, string trackId = null)
        {
            if (string.IsNullOrWhiteSpace(name)) return "A track needs a name";
            if (name.Length > Track.MaxNameLength) return $"A track's name can be at most {Track.MaxNameLength} characters";
            if (tracks.Any(t => t.Id != trackId && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))) return $"There is already a track named \"{name}\"";
            return null;
        }

        // Null when these roads, in driving order, can be a track's route, or the reason they can't: each road meets
        // the next and the last meets the first, using each road once.
        public string CheckTrackRoute(IReadOnlyList<string> route)
        {
            if (route.FirstOrDefault(id => roads.All(r => r.Id != id)) is { } missing) return $"No road \"{missing}\"";
            if (route.Distinct().Count() < route.Count) return "A track's route can't use a road twice";
            return Loop(route) == null ? "A track's roads must form a closed loop, each meeting the next" : null;
        }

        // The track's roads in driving order, each with whether it's driven from Start to End; null when they no
        // longer form a closed loop: the track is open.
        public IReadOnlyList<(Road road, bool forward)> Loop(Track track) => Loop(track.route);

        List<(Road road, bool forward)> Loop(IReadOnlyList<string> route)
        {
            var rs = route.Select(id => roads.FirstOrDefault(r => r.Id == id)).ToList();
            if (rs.Count < 2 || rs.Contains(null) || rs.Distinct().Count() < rs.Count) return null;
            Node start = rs[1].Touches(rs[0].End) ? rs[0].Start : rs[0].End, at = start;
            var loop = new List<(Road, bool)>();
            foreach (var r in rs)
            {
                if (r.Start == at) { loop.Add((r, true)); at = r.End; }
                else if (r.End == at) { loop.Add((r, false)); at = r.Start; }
                else return null;
            }
            return at == start ? loop : null;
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
                if (roads.FirstOrDefault(o => o != r && Cross(r, o)) is { } other)
                    throw new LayoutException($"Road \"{r.Id}\" would cross road \"{other.Id}\" without a shared node");
            }
        }

        // Whether two roads' centre lines cross away from their ends. Touching at an end isn't crossing.
        static bool Cross(Road r, Road o)
        {
            static Rect Hull(Road x) => Rect.MinMaxRect(
                Mathf.Min(x.Start.Position.x, x.StartControl.x, x.EndControl.x, x.End.Position.x) - 0.1f, Mathf.Min(x.Start.Position.y, x.StartControl.y, x.EndControl.y, x.End.Position.y) - 0.1f,
                Mathf.Max(x.Start.Position.x, x.StartControl.x, x.EndControl.x, x.End.Position.x) + 0.1f, Mathf.Max(x.Start.Position.y, x.StartControl.y, x.EndControl.y, x.End.Position.y) + 0.1f);
            static float Cross2(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
            if (!Hull(r).Overlaps(Hull(o))) return false;
            var a = LayoutGeometry.Centreline(r);
            var b = LayoutGeometry.Centreline(o);
            var ends = new[] { r.Start.Position, r.End.Position, o.Start.Position, o.End.Position };
            for (int i = 0; i + 1 < a.Count; i++)
                for (int j = 0; j + 1 < b.Count; j++)
                {
                    Vector2 d1 = a[i + 1].p - a[i].p, d2 = b[j + 1].p - b[j].p, q = b[j].p - a[i].p;
                    float den = Cross2(d1, d2);
                    if (Mathf.Abs(den) < 1e-9f) continue;
                    float s = Cross2(q, d2) / den, u = Cross2(q, d1) / den;
                    if (s < 0 || s > 1 || u < 0 || u > 1) continue;
                    var x = a[i].p + d1 * s;
                    if (ends.All(e => Vector2.Distance(e, x) > MinRoadLength)) return true;
                }
            return false;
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
