using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    // Versioned JSON for layouts. Positions are metres on the floor plane: x, and y for the scene's Z axis.
    // Loading checks every reference and rule and throws LayoutException instead of repairing anything.
    // Version 2 added a placed object's elevation and per-axis scale, version 3 the game's own data on walls,
    // openings and placed objects, version 4 rooms, version 5 roads, version 6 road handles, version 7 tracks. Older files
    // still load, their roads straight.
    public static class LayoutJson
    {
        public const int Version = 7;

        [Serializable] class Doc { public int version; public int nextId; public List<NodeDto> nodes = new(); public List<WallDto> walls = new(); public List<RoadDto> roads = new(); public List<ObjectDto> objects = new(); public List<RoomDto> rooms = new(); public List<TrackDto> tracks = new(); }
        [Serializable] class DocV1 { public int nextId; public List<NodeDto> nodes = new(); public List<WallDto> walls = new(); public List<ObjectDtoV1> objects = new(); }
        [Serializable] class ObjectDtoV1 { public string id, placeable; public float x, y, rotation, scale; }
        [Serializable] class NodeDto { public string id; public float x, y; public bool handlesBroken; }
        [Serializable] class WallDto { public string id, start, end, style; public float thickness, height; public List<OpeningDto> openings = new(); public List<DataDto> data = new(); }
        [Serializable] class RoadDto { public string id, start, end, style; public float width; public Vector2 startHandle, endHandle; }
        [Serializable] class OpeningDto { public string id, kind; public float offset, width, height, sill; public bool hingeAtEnd, swingFlipped; public List<DataDto> data = new(); }
        [Serializable] class ObjectDto { public string id, placeable; public float x, y, elevation, rotation; public Vector3 scale; public List<DataDto> data = new(); }
        [Serializable] class RoomDto { public string id, name; public float x, y; public List<DataDto> data = new(); }
        [Serializable] class TrackDto { public string id, name; public List<string> route = new(); public float startLine; }
        [Serializable] class DataDto { public string key, value; }

        static List<DataDto> Data(IReadOnlyDictionary<string, string> d) =>
            d.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new DataDto { key = p.Key, value = p.Value }).ToList();

        static void ReadData(List<DataDto> from, Dictionary<string, string> to, string owner)
        {
            foreach (var p in from ?? new List<DataDto>())
            {
                if (string.IsNullOrWhiteSpace(p.key)) throw new LayoutException($"\"{owner}\" has data without a key");
                if (to.ContainsKey(p.key)) throw new LayoutException($"\"{owner}\" has data key \"{p.key}\" twice");
                if (!string.IsNullOrEmpty(p.value)) to[p.key] = p.value;
            }
        }
        [Serializable] class VersionProbe { public int version; }

        public static string ToJson(Layout layout, bool pretty = true)
        {
            var doc = new Doc
            {
                version = Version,
                nextId = layout.nextId,
                nodes = layout.Nodes.Select(n => new NodeDto { id = n.Id, x = n.Position.x, y = n.Position.y, handlesBroken = n.HandlesBroken }).ToList(),
                walls = layout.Walls.Select(w => new WallDto
                {
                    id = w.Id, start = w.Start.Id, end = w.End.Id, style = w.StyleId ?? "", thickness = w.Thickness, height = w.Height, data = Data(w.Data),
                    openings = w.Openings.Select(o => new OpeningDto
                    {
                        id = o.Id, kind = o.Kind == OpeningKind.Door ? "door" : "window",
                        offset = o.Shape.Offset, width = o.Shape.Width, height = o.Shape.Height, sill = o.Shape.Sill,
                        hingeAtEnd = o.Shape.HingeAtEnd, swingFlipped = o.Shape.SwingFlipped, data = Data(o.Data),
                    }).ToList(),
                }).ToList(),
                roads = layout.Roads.Select(r => new RoadDto { id = r.Id, start = r.Start.Id, end = r.End.Id, style = r.StyleId ?? "", width = r.Width, startHandle = r.StartHandle, endHandle = r.EndHandle }).ToList(),
                objects = layout.Objects.Select(o => new ObjectDto { id = o.Id, placeable = o.PlaceableId, x = o.Position.x, y = o.Position.y, elevation = o.Elevation, rotation = o.Rotation, scale = o.Scale, data = Data(o.Data) }).ToList(),
                rooms = layout.Rooms.Select(r => new RoomDto { id = r.Id, name = r.Name, x = r.Position.x, y = r.Position.y, data = Data(r.Data) }).ToList(),
                tracks = layout.Tracks.Select(t => new TrackDto { id = t.Id, name = t.Name, route = t.Route.ToList(), startLine = t.StartLine }).ToList(),
            };
            return JsonUtility.ToJson(doc, pretty);
        }

        public static Layout FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new LayoutException("Layout JSON is empty");
            int version;
            try { version = JsonUtility.FromJson<VersionProbe>(json).version; }
            catch (ArgumentException e) { throw new LayoutException($"Layout JSON is malformed: {e.Message}"); }
            if (version < 1 || version > Version) throw new LayoutException($"Unsupported layout version {version} (this package reads versions 1 to {Version})");
            Doc doc;
            if (version == 1)
            {
                // Its objects hold a number where version 2 holds a Vector3, so they are read separately.
                var v1 = JsonUtility.FromJson<DocV1>(json);
                doc = new Doc
                {
                    version = 1, nextId = v1.nextId, nodes = v1.nodes, walls = v1.walls,
                    objects = v1.objects.Select(o => new ObjectDto { id = o.id, placeable = o.placeable, x = o.x, y = o.y, rotation = o.rotation, scale = Vector3.one * o.scale }).ToList(),
                };
            }
            else doc = JsonUtility.FromJson<Doc>(json);

            var layout = new Layout();
            var ids = new HashSet<string>();
            void Claim(string id, string what)
            {
                if (string.IsNullOrWhiteSpace(id)) throw new LayoutException($"A {what} has no id");
                if (!ids.Add(id)) throw new LayoutException($"Duplicate id \"{id}\"");
            }

            var nodes = new Dictionary<string, Node>();
            foreach (var n in doc.nodes)
            {
                Claim(n.id, "node");
                var node = new Node(n.id, new Vector2(n.x, n.y)) { HandlesBroken = n.handlesBroken };
                nodes[n.id] = node;
                layout.nodes.Add(node);
            }
            Node Ref(string id, string owner) => id != null && nodes.TryGetValue(id, out var n) ? n : throw new LayoutException($"{owner} refers to missing node \"{id}\"");

            foreach (var w in doc.walls)
            {
                Claim(w.id, "wall");
                var wall = new Wall(w.id, Ref(w.start, $"Wall \"{w.id}\""), Ref(w.end, $"Wall \"{w.id}\""), w.thickness, w.height, string.IsNullOrEmpty(w.style) ? null : w.style);
                if (wall.Start == wall.End) throw new LayoutException($"Wall \"{w.id}\" starts and ends at the same node");
                foreach (var o in w.openings)
                {
                    Claim(o.id, "opening");
                    var kind = o.kind switch
                    {
                        "door" => OpeningKind.Door,
                        "window" => OpeningKind.Window,
                        _ => throw new LayoutException($"Opening \"{o.id}\" has unknown kind \"{o.kind}\""),
                    };
                    var opening = new Opening(o.id, kind, new OpeningShape
                    {
                        Offset = o.offset, Width = o.width, Height = o.height, Sill = o.sill, HingeAtEnd = o.hingeAtEnd, SwingFlipped = o.swingFlipped,
                    });
                    ReadData(o.data, opening.data, o.id);
                    wall.openings.Add(opening);
                }
                ReadData(w.data, wall.data, w.id);
                layout.walls.Add(wall);
            }

            foreach (var r in doc.roads ?? new List<RoadDto>())
            {
                Claim(r.id, "road");
                var road = new Road(r.id, Ref(r.start, $"Road \"{r.id}\""), Ref(r.end, $"Road \"{r.id}\""), r.width, string.IsNullOrEmpty(r.style) ? null : r.style, r.startHandle, r.endHandle);
                if (road.Start == road.End) throw new LayoutException($"Road \"{r.id}\" starts and ends at the same node");
                layout.roads.Add(road);
            }

            foreach (var o in doc.objects)
            {
                Claim(o.id, "placed object");
                if (string.IsNullOrWhiteSpace(o.placeable)) throw new LayoutException($"Placed object \"{o.id}\" has no placeable");
                try { PlacedObject.Check(o.scale, o.elevation); }
                catch (LayoutException e) { throw new LayoutException($"Placed object \"{o.id}\": {e.Message}"); }
                var placed = new PlacedObject(o.id, o.placeable, new Vector2(o.x, o.y), o.elevation, o.rotation, o.scale);
                ReadData(o.data, placed.data, o.id);
                layout.objects.Add(placed);
            }

            // Rooms may be open, so only their names are checked here.
            foreach (var r in doc.rooms ?? new List<RoomDto>())
            {
                Claim(r.id, "room");
                if (layout.CheckRoomName(r.name) is { } reason) throw new LayoutException($"Room \"{r.id}\": {reason}");
                var room = new Room(r.id, r.name, new Vector2(r.x, r.y));
                ReadData(r.data, room.data, r.id);
                layout.rooms.Add(room);
            }

            // Tracks may be open, so only their names are checked here.
            foreach (var t in doc.tracks ?? new List<TrackDto>())
            {
                Claim(t.id, "track");
                if (layout.CheckTrackName(t.name) is { } reason) throw new LayoutException($"Track \"{t.id}\": {reason}");
                layout.tracks.Add(new Track(t.id, t.name, t.route ?? new List<string>(), t.startLine));
            }

            if (layout.nodes.Any(n => !layout.WallsAt(n).Any() && !layout.RoadsAt(n).Any())) throw new LayoutException("A node has no walls or roads");
            foreach (var n in layout.nodes) layout.ValidateNode(n);
            var pairs = new HashSet<(Node, Node)>();
            foreach (var w in layout.walls)
                if (!pairs.Add(string.CompareOrdinal(w.Start.Id, w.End.Id) < 0 ? (w.Start, w.End) : (w.End, w.Start)))
                    throw new LayoutException($"Wall \"{w.Id}\" duplicates another wall between the same nodes");
            pairs.Clear();
            foreach (var r in layout.roads)
                if (!pairs.Add(string.CompareOrdinal(r.Start.Id, r.End.Id) < 0 ? (r.Start, r.End) : (r.End, r.Start)))
                    throw new LayoutException($"Road \"{r.Id}\" duplicates another road between the same nodes");
            layout.Validate(layout.walls);
            layout.ValidateRoads(layout.roads);

            layout.nextId = Math.Max(doc.nextId, ids.Concat(layout.tracks.SelectMany(t => t.route)).Select(SuffixNumber).DefaultIfEmpty(0).Max());
            return layout;
        }

        // New ids never collide with loaded ones, even if a hand-edited file has a stale nextId.
        static int SuffixNumber(string id)
        {
            int dash = id.LastIndexOf('-');
            return dash >= 0 && int.TryParse(id.Substring(dash + 1), out int n) ? n : 0;
        }
    }
}
