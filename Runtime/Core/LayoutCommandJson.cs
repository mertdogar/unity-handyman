using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    // Versioned JSON for edit commands, so edits can be sent to other players, checked by a server or kept as a
    // log. Commands are deterministic: the same commands executed in the same order on the same layout give the
    // same layout, ids included.
    public static class LayoutCommandJson
    {
        public const int Version = 1;

        [Serializable] class Doc { public int version; public List<Dto> commands = new(); }
        [Serializable] class VersionProbe { public int version; }

        [Serializable]
        class Dto
        {
            public int version;
            public string type;
            public string wall, node, opening, @object, placeable, style, kind, element, key, value, room, name, road, track;
            public string[] route;
            public Vector2 from, to, delta, position, handle;
            public float thickness, height, rotation, elevation, width;
            public Vector3 scale;
            public bool connect, smooth, broken;
            public ShapeDto shape;
        }

        [Serializable] class ShapeDto { public float offset, width, height, sill; public bool hingeAtEnd, swingFlipped; }

        public static string ToJson(LayoutCommand command, bool pretty = false)
        {
            var dto = ToDto(command);
            dto.version = Version;
            return JsonUtility.ToJson(dto, pretty);
        }

        public static string ToJson(IEnumerable<LayoutCommand> commands, bool pretty = false) =>
            JsonUtility.ToJson(new Doc { version = Version, commands = commands.Select(ToDto).ToList() }, pretty);

        public static LayoutCommand FromJson(string json)
        {
            CheckVersion(json, "Command");
            return FromDto(JsonUtility.FromJson<Dto>(json));
        }

        public static List<LayoutCommand> FromJsonList(string json)
        {
            CheckVersion(json, "Command list");
            return JsonUtility.FromJson<Doc>(json).commands.Select(FromDto).ToList();
        }

        static void CheckVersion(string json, string what)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new LayoutException($"{what} JSON is empty");
            int version;
            try { version = JsonUtility.FromJson<VersionProbe>(json).version; }
            catch (ArgumentException e) { throw new LayoutException($"{what} JSON is malformed: {e.Message}"); }
            if (version != Version) throw new LayoutException($"Unsupported command version {version} (this package reads version {Version})");
        }

        static Dto ToDto(LayoutCommand command) => command switch
        {
            AddWall c => new Dto { type = "addWall", from = c.From, to = c.To, thickness = c.Thickness, height = c.Height, style = c.StyleId ?? "" },
            MoveNode c => new Dto { type = "moveNode", node = c.NodeId, to = c.To, connect = c.Connect },
            MoveWall c => new Dto { type = "moveWall", wall = c.WallId, delta = c.Delta },
            SetWall c => new Dto { type = "setWall", wall = c.WallId, thickness = c.Thickness, height = c.Height, style = c.StyleId ?? "" },
            RemoveWall c => new Dto { type = "removeWall", wall = c.WallId },
            RemoveNode c => new Dto { type = "removeNode", node = c.NodeId },
            AddRoad c => new Dto { type = "addRoad", from = c.From, to = c.To, width = c.Width, style = c.StyleId ?? "", smooth = c.Smooth },
            SetRoadHandle c => new Dto { type = "setRoadHandle", road = c.RoadId, node = c.NodeId, handle = c.Handle, broken = c.Broken },
            RemoveRoad c => new Dto { type = "removeRoad", road = c.RoadId },
            AddOpening c => new Dto { type = "addOpening", wall = c.WallId, kind = Kind(c.Kind), shape = Shape(c.Shape) },
            SetOpening c => new Dto { type = "setOpening", opening = c.OpeningId, shape = Shape(c.Shape) },
            RemoveOpening c => new Dto { type = "removeOpening", opening = c.OpeningId },
            PlaceObject c => new Dto { type = "placeObject", placeable = c.PlaceableId, position = c.Position, rotation = c.Rotation, scale = c.Scale, elevation = c.Elevation },
            SetObjectTransform c => new Dto { type = "setObjectTransform", @object = c.ObjectId, position = c.Position, rotation = c.Rotation, scale = c.Scale, elevation = c.Elevation },
            RemoveObject c => new Dto { type = "removeObject", @object = c.ObjectId },
            AddRoom c => new Dto { type = "addRoom", name = c.Name, position = c.Position },
            RenameRoom c => new Dto { type = "renameRoom", room = c.RoomId, name = c.Name },
            MoveRoom c => new Dto { type = "moveRoom", room = c.RoomId, position = c.Position },
            RemoveRoom c => new Dto { type = "removeRoom", room = c.RoomId },
            AddTrack c => new Dto { type = "addTrack", name = c.Name, route = c.Route.ToArray() },
            RenameTrack c => new Dto { type = "renameTrack", track = c.TrackId, name = c.Name },
            RerouteTrack c => new Dto { type = "rerouteTrack", track = c.TrackId, route = c.Route.ToArray() },
            MoveStartLine c => new Dto { type = "moveStartLine", track = c.TrackId, position = c.Position },
            RemoveTrack c => new Dto { type = "removeTrack", track = c.TrackId },
            SetData c => new Dto { type = "setData", element = c.ElementId, key = c.Key, value = c.Value ?? "" },
            _ => throw new LayoutException($"{command.GetType().Name} can't be saved as JSON"),
        };

        static LayoutCommand FromDto(Dto d) => d.type switch
        {
            "addWall" => new AddWall(d.from, d.to, d.thickness, d.height, NullIfEmpty(d.style)),
            "moveNode" => new MoveNode(d.node, d.to, d.connect),
            "moveWall" => new MoveWall(d.wall, d.delta),
            "setWall" => new SetWall(d.wall, d.thickness, d.height, NullIfEmpty(d.style)),
            "removeWall" => new RemoveWall(d.wall),
            "removeNode" => new RemoveNode(d.node),
            "addRoad" => new AddRoad(d.from, d.to, d.width, NullIfEmpty(d.style), d.smooth),
            "setRoadHandle" => new SetRoadHandle(d.road, d.node, d.handle, d.broken),
            "removeRoad" => new RemoveRoad(d.road),
            "addOpening" => new AddOpening(d.wall, ParseKind(d.kind), Shape(d.shape)),
            "setOpening" => new SetOpening(d.opening, Shape(d.shape)),
            "removeOpening" => new RemoveOpening(d.opening),
            "placeObject" => new PlaceObject(d.placeable, d.position, d.rotation, d.scale, d.elevation),
            "setObjectTransform" => new SetObjectTransform(d.@object, d.position, d.rotation, d.scale, d.elevation),
            "removeObject" => new RemoveObject(d.@object),
            "addRoom" => new AddRoom(d.name, d.position),
            "renameRoom" => new RenameRoom(d.room, d.name),
            "moveRoom" => new MoveRoom(d.room, d.position),
            "removeRoom" => new RemoveRoom(d.room),
            "addTrack" => new AddTrack(d.name, d.route),
            "renameTrack" => new RenameTrack(d.track, d.name),
            "rerouteTrack" => new RerouteTrack(d.track, d.route),
            "moveStartLine" => new MoveStartLine(d.track, d.position),
            "removeTrack" => new RemoveTrack(d.track),
            "setData" => new SetData(d.element, d.key, NullIfEmpty(d.value)),
            _ => throw new LayoutException($"Unknown command type \"{d.type}\""),
        };

        static string Kind(OpeningKind k) => k == OpeningKind.Door ? "door" : "window";

        static OpeningKind ParseKind(string k) => k switch
        {
            "door" => OpeningKind.Door,
            "window" => OpeningKind.Window,
            _ => throw new LayoutException($"Unknown opening kind \"{k}\""),
        };

        static ShapeDto Shape(OpeningShape s) => new() { offset = s.Offset, width = s.Width, height = s.Height, sill = s.Sill, hingeAtEnd = s.HingeAtEnd, swingFlipped = s.SwingFlipped };

        static OpeningShape Shape(ShapeDto s) => s == null ? default : new OpeningShape
        {
            Offset = s.offset, Width = s.width, Height = s.height, Sill = s.sill, HingeAtEnd = s.hingeAtEnd, SwingFlipped = s.swingFlipped,
        };

        static string NullIfEmpty(string s) => string.IsNullOrEmpty(s) ? null : s;
    }
}
