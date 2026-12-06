using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    // One change to a layout. Commands are plain data and deterministic: applying the same commands
    // to the same layout always yields the same result, including generated ids. See ADR 0001.
    public abstract class LayoutCommand
    {
        internal abstract void Apply(Layout layout);

        protected static void ValidateAround(Layout layout, params Node[] nodes)
        {
            layout.Validate(layout.walls.Where(w => nodes.Any(w.Touches)).ToList());
            layout.ValidateRoads(layout.roads.Where(r => nodes.Any(r.Touches)).ToList());
            foreach (var n in nodes) layout.ValidateNode(n);
        }
    }

    // Ends that land exactly on a node reuse it; ends on another wall's centerline split that wall into a T junction.
    public sealed class AddWall : LayoutCommand
    {
        public readonly Vector2 From, To;
        public readonly float Thickness, Height;
        public readonly string StyleId;
        public string WallId { get; private set; }

        public AddWall(Vector2 from, Vector2 to, float thickness, float height, string styleId = null)
        {
            From = from; To = to; Thickness = thickness; Height = height; StyleId = styleId;
        }

        internal override void Apply(Layout layout)
        {
            if (Vector2.Distance(From, To) < Layout.MinWallLength) throw new LayoutException($"A wall must be at least {Layout.MinWallLength} m long");
            if (Thickness <= 0 || Height <= 0) throw new LayoutException("A wall needs a positive thickness and height");
            var a = layout.ResolvePoint(From);
            var b = layout.ResolvePoint(To);
            WallId = layout.AddWall(a, b, Thickness, Height, StyleId).Id;
            ValidateAround(layout, a, b);
        }
    }

    // With connect, landing exactly on another node merges into it, and landing on a wall's centerline or a road's curve makes a T junction.
    public sealed class MoveNode : LayoutCommand
    {
        public readonly string NodeId;
        public readonly Vector2 To;
        public readonly bool Connect;
        public string ResultNodeId { get; private set; }

        public MoveNode(string nodeId, Vector2 to, bool connect = true) { NodeId = nodeId; To = to; Connect = connect; }

        internal override void Apply(Layout layout)
        {
            var n = layout.GetNode(NodeId);
            n.Position = To;
            ResultNodeId = n.Id;
            if (Connect)
            {
                var other = layout.FindNode(To, Layout.Epsilon, n);
                if (other == null)
                {
                    var wall = layout.FindWallInterior(To, 0, out float along, n);
                    if (wall != null && wall.Across(To) <= Layout.Epsilon) other = layout.SplitWall(wall, along);
                    else other = layout.SplitRoadAt(To, n);
                }
                if (other != null) { layout.MergeNode(n, other); n = other; ResultNodeId = other.Id; }
            }
            ValidateAround(layout, n);
        }
    }

    public sealed class MoveWall : LayoutCommand
    {
        public readonly string WallId;
        public readonly Vector2 Delta;

        public MoveWall(string wallId, Vector2 delta) { WallId = wallId; Delta = delta; }

        internal override void Apply(Layout layout)
        {
            var w = layout.GetWall(WallId);
            w.Start.Position += Delta;
            w.End.Position += Delta;
            ValidateAround(layout, w.Start, w.End);
        }
    }

    public sealed class SetWall : LayoutCommand
    {
        public readonly string WallId;
        public readonly float Thickness, Height;
        public readonly string StyleId;

        public SetWall(string wallId, float thickness, float height, string styleId = null)
        {
            WallId = wallId; Thickness = thickness; Height = height; StyleId = styleId;
        }

        internal override void Apply(Layout layout)
        {
            var w = layout.GetWall(WallId);
            w.Thickness = Thickness; w.Height = Height; w.StyleId = StyleId;
            layout.Validate(new[] { w });
        }
    }

    // Nodes left with no walls are removed too.
    public sealed class RemoveWall : LayoutCommand
    {
        public readonly string WallId;
        public RemoveWall(string wallId) { WallId = wallId; }

        internal override void Apply(Layout layout)
        {
            layout.walls.Remove(layout.GetWall(WallId));
            layout.Prune();
        }
    }

    public sealed class RemoveNode : LayoutCommand
    {
        public readonly string NodeId;
        public RemoveNode(string nodeId) { NodeId = nodeId; }

        internal override void Apply(Layout layout)
        {
            var n = layout.GetNode(NodeId);
            layout.walls.RemoveAll(w => w.Touches(n));
            layout.roads.RemoveAll(r => r.Touches(n));
            layout.Prune();
        }
    }

    // Ends that land exactly on a road's node reuse it; an end on a road's curve splits that road; an end on a wall's node is refused. Ends never split a wall.
    // A straight road has no handles. A smooth one sets the handles at each end that meets exactly one other road in line
    // with it, so the roads curve through that node.
    public sealed class AddRoad : LayoutCommand
    {
        public readonly Vector2 From, To;
        public readonly float Width;
        public readonly string StyleId;
        public readonly bool Smooth;
        public string RoadId { get; private set; }

        public AddRoad(Vector2 from, Vector2 to, float width, string styleId = null, bool smooth = false)
        {
            From = from; To = to; Width = width; StyleId = styleId; Smooth = smooth;
        }

        internal override void Apply(Layout layout)
        {
            if (Vector2.Distance(From, To) < Layout.MinRoadLength) throw new LayoutException($"A road must be at least {Layout.MinRoadLength} m long");
            if (Width <= 0) throw new LayoutException("A road needs a positive width");
            var a = layout.ResolvePoint(From, road: true);
            var b = layout.ResolvePoint(To, road: true);
            var road = layout.AddRoad(a, b, Width, StyleId);
            RoadId = road.Id;
            if (Smooth)
                foreach (var (n, far) in new[] { (a, b), (b, a) })
                {
                    var others = layout.RoadsAt(n).Where(r => r != road).ToList();
                    if (others.Count != 1) continue;
                    var other = others[0];
                    var otherFar = other.Start == n ? other.End : other.Start;
                    float reach = Mathf.Min(Vector2.Distance(n.Position, far.Position), Vector2.Distance(n.Position, otherFar.Position)) / 3;
                    var handle = (far.Position - otherFar.Position).normalized * reach;
                    road.SetHandle(n, handle);
                    other.SetHandle(n, -handle);
                    n.HandlesBroken = false;
                }
            ValidateAround(layout, a, b);
        }
    }

    // Sets a road's handle at one of its nodes. Where exactly two roads meet there and the node's handles aren't broken,
    // the other road's handle follows, mirrored, so the road runs smoothly through.
    public sealed class SetRoadHandle : LayoutCommand
    {
        public readonly string RoadId, NodeId;
        public readonly Vector2 Handle;
        public readonly bool Broken;

        public SetRoadHandle(string roadId, string nodeId, Vector2 handle, bool broken = false)
        {
            RoadId = roadId; NodeId = nodeId; Handle = handle; Broken = broken;
        }

        internal override void Apply(Layout layout)
        {
            var road = layout.GetRoad(RoadId);
            var n = layout.GetNode(NodeId);
            road.SetHandle(n, Handle);
            n.HandlesBroken = Broken;
            var others = layout.RoadsAt(n).Where(r => r != road).ToList();
            if (others.Count == 1 && !Broken) others[0].SetHandle(n, -Handle);
            ValidateAround(layout, n);
        }
    }

    // Nodes left with no roads are removed too.
    public sealed class RemoveRoad : LayoutCommand
    {
        public readonly string RoadId;
        public RemoveRoad(string roadId) { RoadId = roadId; }

        internal override void Apply(Layout layout)
        {
            layout.roads.Remove(layout.GetRoad(RoadId));
            layout.Prune();
        }
    }

    public sealed class AddOpening : LayoutCommand
    {
        public readonly string WallId;
        public readonly OpeningKind Kind;
        public readonly OpeningShape Shape;
        public string OpeningId { get; private set; }

        public AddOpening(string wallId, OpeningKind kind, OpeningShape shape) { WallId = wallId; Kind = kind; Shape = shape; }

        internal override void Apply(Layout layout)
        {
            var w = layout.GetWall(WallId);
            if (!LayoutGeometry.Fits(w, Kind, Shape)) throw new LayoutException($"The {Kind.ToString().ToLowerInvariant()} doesn't fit in wall \"{w.Id}\"");
            var o = new Opening(layout.NewId(Kind == OpeningKind.Door ? "door" : "window"), Kind, Shape);
            w.openings.Add(o);
            OpeningId = o.Id;
        }
    }

    public sealed class SetOpening : LayoutCommand
    {
        public readonly string OpeningId;
        public readonly OpeningShape Shape;
        public SetOpening(string openingId, OpeningShape shape) { OpeningId = openingId; Shape = shape; }

        internal override void Apply(Layout layout)
        {
            var o = layout.GetOpening(OpeningId, out var w);
            if (!LayoutGeometry.Fits(w, o.Kind, Shape, o.Id)) throw new LayoutException($"Opening \"{o.Id}\" doesn't fit there");
            o.Shape = Shape;
        }
    }

    public sealed class RemoveOpening : LayoutCommand
    {
        public readonly string OpeningId;
        public RemoveOpening(string openingId) { OpeningId = openingId; }

        internal override void Apply(Layout layout)
        {
            var o = layout.GetOpening(OpeningId, out var w);
            w.openings.Remove(o);
        }
    }

    public sealed class PlaceObject : LayoutCommand
    {
        public readonly string PlaceableId;
        public readonly Vector2 Position;
        public readonly float Rotation, Elevation;
        public readonly Vector3 Scale;
        public string ObjectId { get; private set; }

        // scale defaults to (1, 1, 1).
        public PlaceObject(string placeableId, Vector2 position, float rotation = 0, Vector3? scale = null, float elevation = 0)
        {
            PlaceableId = placeableId; Position = position; Rotation = rotation; Scale = scale ?? Vector3.one; Elevation = elevation;
        }

        internal override void Apply(Layout layout)
        {
            if (string.IsNullOrWhiteSpace(PlaceableId)) throw new LayoutException("A placed object needs a placeable id");
            PlacedObject.Check(Scale, Elevation);
            var o = new PlacedObject(layout.NewId("object"), PlaceableId, Position, Elevation, Rotation, Scale);
            layout.objects.Add(o);
            ObjectId = o.Id;
        }
    }

    public sealed class SetObjectTransform : LayoutCommand
    {
        public readonly string ObjectId;
        public readonly Vector2 Position;
        public readonly float Rotation, Elevation;
        public readonly Vector3 Scale;

        public SetObjectTransform(string objectId, Vector2 position, float rotation, Vector3 scale, float elevation)
        {
            ObjectId = objectId; Position = position; Rotation = rotation; Scale = scale; Elevation = elevation;
        }

        internal override void Apply(Layout layout)
        {
            PlacedObject.Check(Scale, Elevation);
            var o = layout.GetObject(ObjectId);
            o.Position = Position; o.Rotation = Rotation; o.Scale = Scale; o.Elevation = Elevation;
        }
    }

    public sealed class RemoveObject : LayoutCommand
    {
        public readonly string ObjectId;
        public RemoveObject(string objectId) { ObjectId = objectId; }
        internal override void Apply(Layout layout) => layout.objects.Remove(layout.GetObject(ObjectId));
    }

    // Refused unless the point is in an enclosed space with a door and no other room, and the name is free.
    public sealed class AddRoom : LayoutCommand
    {
        public readonly string Name;
        public readonly Vector2 Position;
        public string RoomId { get; private set; }

        public AddRoom(string name, Vector2 position) { Name = name; Position = position; }

        internal override void Apply(Layout layout)
        {
            if ((layout.CheckRoomName(Name) ?? layout.CheckRoomPosition(Position)) is { } reason) throw new LayoutException(reason);
            var r = new Room(layout.NewId("room"), Name, Position);
            layout.rooms.Add(r);
            RoomId = r.Id;
        }
    }

    public sealed class RenameRoom : LayoutCommand
    {
        public readonly string RoomId, Name;
        public RenameRoom(string roomId, string name) { RoomId = roomId; Name = name; }

        internal override void Apply(Layout layout)
        {
            var r = layout.GetRoom(RoomId);
            if (layout.CheckRoomName(Name, r.Id) is { } reason) throw new LayoutException(reason);
            r.Name = Name;
        }
    }

    // The new point follows the same rules as AddRoom's.
    public sealed class MoveRoom : LayoutCommand
    {
        public readonly string RoomId;
        public readonly Vector2 Position;
        public MoveRoom(string roomId, Vector2 position) { RoomId = roomId; Position = position; }

        internal override void Apply(Layout layout)
        {
            var r = layout.GetRoom(RoomId);
            if (layout.CheckRoomPosition(Position, r.Id) is { } reason) throw new LayoutException(reason);
            r.Position = Position;
        }
    }

    public sealed class RemoveRoom : LayoutCommand
    {
        public readonly string RoomId;
        public RemoveRoom(string roomId) { RoomId = roomId; }
        internal override void Apply(Layout layout) => layout.rooms.Remove(layout.GetRoom(RoomId));
    }

    // Refused unless the name is free and the roads, in driving order, form a closed loop. The start line goes where
    // the first road is driven from.
    public sealed class AddTrack : LayoutCommand
    {
        public readonly string Name;
        public readonly IReadOnlyList<string> Route;
        public string TrackId { get; private set; }

        public AddTrack(string name, IEnumerable<string> route) { Name = name; Route = route?.ToArray() ?? new string[0]; }

        internal override void Apply(Layout layout)
        {
            if ((layout.CheckTrackName(Name) ?? layout.CheckTrackRoute(Route)) is { } reason) throw new LayoutException(reason);
            var t = new Track(layout.NewId("track"), Name, Route, 0);
            layout.tracks.Add(t);
            TrackId = t.Id;
        }
    }

    public sealed class RenameTrack : LayoutCommand
    {
        public readonly string TrackId, Name;
        public RenameTrack(string trackId, string name) { TrackId = trackId; Name = name; }

        internal override void Apply(Layout layout)
        {
            var t = layout.GetTrack(TrackId);
            if (layout.CheckTrackName(Name, t.Id) is { } reason) throw new LayoutException(reason);
            t.Name = Name;
        }
    }

    // The new route follows AddTrack's rules. The start line stays where it is if the new route runs through it, and
    // otherwise goes where the first road is driven from.
    public sealed class RerouteTrack : LayoutCommand
    {
        public readonly string TrackId;
        public readonly IReadOnlyList<string> Route;
        public RerouteTrack(string trackId, IEnumerable<string> route) { TrackId = trackId; Route = route?.ToArray() ?? new string[0]; }

        internal override void Apply(Layout layout)
        {
            var t = layout.GetTrack(TrackId);
            if (layout.CheckTrackRoute(Route) is { } reason) throw new LayoutException(reason);
            var start = layout.PointAlong(t, 0);
            t.route.Clear();
            t.route.AddRange(Route);
            t.StartLine = start is { } s && LayoutGeometry.RouteDistance(layout.Loop(t), s.point, 0) is { } d ? d : 0;
        }
    }

    // Puts the start line across the track where its route passes nearest the point, which must be on one of its roads.
    // Refused while the track is open.
    public sealed class MoveStartLine : LayoutCommand
    {
        public readonly string TrackId;
        public readonly Vector2 Position;
        public MoveStartLine(string trackId, Vector2 position) { TrackId = trackId; Position = position; }

        internal override void Apply(Layout layout)
        {
            var t = layout.GetTrack(TrackId);
            var loop = layout.Loop(t) ?? throw new LayoutException($"Track \"{t.Name}\" is open: its roads no longer form a loop");
            t.StartLine = LayoutGeometry.RouteDistance(loop, Position, 0) ?? throw new LayoutException("A start line must be on one of its track's roads");
        }
    }

    public sealed class RemoveTrack : LayoutCommand
    {
        public readonly string TrackId;
        public RemoveTrack(string trackId) { TrackId = trackId; }
        internal override void Apply(Layout layout) => layout.tracks.Remove(layout.GetTrack(TrackId));
    }

    // Sets one of the game's own values on a wall, opening, placed object or room. A null or empty value removes the key.
    public sealed class SetData : LayoutCommand
    {
        public readonly string ElementId, Key, Value;
        public SetData(string elementId, string key, string value) { ElementId = elementId; Key = key; Value = value; }

        internal override void Apply(Layout layout)
        {
            if (string.IsNullOrWhiteSpace(Key)) throw new LayoutException("Data needs a key");
            var data = layout.DataOf(ElementId);
            if (string.IsNullOrEmpty(Value)) data.Remove(Key);
            else data[Key] = Value;
        }
    }

    // A game's own rule: return null to allow an edit, or the reason to refuse it. `before` and `after` are the
    // layout without and with the edit; don't modify them.
    public delegate string LayoutRule(LayoutCommand command, Layout before, Layout after);

    // Owns the current layout. Undo rebuilds it by replaying the remaining commands from the starting layout.
    public sealed class LayoutHistory
    {
        readonly Layout start;
        readonly List<LayoutCommand> commands = new();
        int applied;
        Layout committed; // set while a preview is showing

        public Layout Layout { get; private set; }
        // A copy of the layout the history started from, before any edit.
        public Layout Start => start.Clone();
        public event System.Action Changed;
        // A new edit was executed and recorded. Not raised for previews, undo or redo.
        public event System.Action<LayoutCommand> Executed;
        // Checked on Execute and Preview, after the built-in rules. Undo and Redo replay recorded edits unchecked.
        public List<LayoutRule> Rules { get; } = new();

        public LayoutHistory(Layout start = null)
        {
            this.start = (start ?? new Layout()).Clone();
            Layout = this.start.Clone();
        }

        public bool CanUndo => applied > 0;
        public bool CanRedo => applied < commands.Count;
        public bool IsPreviewing => committed != null;
        // The layout without the preview: what Undo, Save and counts should see.
        public Layout Committed => committed ?? Layout;
        public IEnumerable<LayoutCommand> Applied => commands.Take(applied);

        // Shows what a command would do without recording it, e.g. while dragging. Each preview replaces the
        // last one; Execute, Undo, Redo and CancelPreview end it. A command that breaks a rule throws and
        // leaves the previous preview showing.
        public T Preview<T>(T command) where T : LayoutCommand
        {
            var l = (committed ?? Layout).Clone();
            command.Apply(l);
            Check(command, committed ?? Layout, l);
            committed ??= Layout;
            Layout = l;
            Changed?.Invoke();
            return command;
        }

        public void CancelPreview()
        {
            if (committed == null) return;
            Layout = committed;
            committed = null;
            Changed?.Invoke();
        }

        bool EndPreview()
        {
            if (committed == null) return false;
            Layout = committed;
            committed = null;
            return true;
        }

        // A command that breaks a rule throws LayoutException and leaves the layout as it was.
        public T Execute<T>(T command) where T : LayoutCommand
        {
            EndPreview();
            var before = Layout.Clone();
            try { command.Apply(Layout); Check(command, before, Layout); }
            catch { Layout = before; throw; }
            commands.RemoveRange(applied, commands.Count - applied);
            commands.Add(command);
            applied++;
            Changed?.Invoke();
            Executed?.Invoke(command);
            return command;
        }

        void Check(LayoutCommand command, Layout before, Layout after)
        {
            foreach (var rule in Rules)
                if (rule(command, before, after) is { } reason) throw new LayoutException(reason);
        }

        public void Undo()
        {
            if (!CanUndo) { if (EndPreview()) Changed?.Invoke(); return; }
            EndPreview();
            applied--;
            var l = start.Clone();
            for (int i = 0; i < applied; i++) commands[i].Apply(l);
            Layout = l;
            Changed?.Invoke();
        }

        public void Redo()
        {
            if (!CanRedo) { if (EndPreview()) Changed?.Invoke(); return; }
            EndPreview();
            commands[applied++].Apply(Layout);
            Changed?.Invoke();
        }
    }
}
