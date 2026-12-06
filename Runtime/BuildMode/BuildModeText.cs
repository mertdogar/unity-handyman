using System;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    // Every word Build mode's UI shows. Edit it on BuildModePanel, or assign a translated copy from code and call
    // BuildModePanel.Rebuild(). Templates use string.Format placeholders ({0}, {1:0.00}); keep their order.
    // A custom UI can call these methods to reuse the same wording.
    [Serializable]
    public sealed class BuildModeText
    {
        public string title = "Handyman";
        public string walkHint = "Walk mode · Tab to build · T opens the nearest door";
        public string walkAround = "Walk around (Tab)";
        [Tooltip("Select, Wall, Window, Door, Object, Room, Road, Track.")]
        public string[] tools = { "Select", "Wall", "Window", "Door", "Object", "Room", "Road", "Track" };
        public string toolKey = "Key {0}";
        public string undo = "Undo", redo = "Redo", delete = "Delete", openClose = "Open/Close";
        public string animation = "Animation";

        [Header("Rooms")]
        public string roomName = "Name", createRoom = "Create room", renameRoom = "Rename";
        public string roomLabel = "{0}", openRoomLabel = "{0} (open)";
        [TextArea] public string room = "Room: {0}\n{1} · Delete removes it";
        public string closedRoom = "Enclosed, {0}", openRoom = "Open: the walls have a gap (red nodes)";
        public string oneDoor = "{0} door", manyDoors = "{0} doors";
        [TextArea] public string pendingRoom = "New room: type a name and press Enter.";

        [Header("Tracks")]
        public string createTrack = "Create track";
        public string trackLabel = "{0}", openTrackLabel = "{0} (open)";
        [TextArea] public string track = "Track: {0}\n{1} · Click its roads to move the start line · Delete removes it";
        public string closedTrack = "{0:0.0} m lap", openTrack = "Open: its roads no longer form a loop";
        [TextArea] public string pendingRoute = "New track: {0} picked. Click roads in driving order until they close a loop; click the last one again to drop it.";
        [TextArea] public string pendingTrack = "New track: the roads close a loop. Type a name and press Enter.";

        [Header("Catalog")]
        public string noCatalog = "Assign a Catalog to the LayoutView to place objects.";
        public string otherCategory = "Other";
        public string snapsAgainstWalls = "Snaps against walls";

        [Header("Selection: {0}, {1}… are the values shown")]
        [TextArea] public string wall = "Wall: {0:0.00} m long, {1:0.0} m high, {2:0.00} m thick\nArrows move (Shift 0.1 m) · +/- height · [ ] thickness · Delete";
        [TextArea] public string node = "Node at ({0:0.0}, {1:0.0}), {2}\nDrag onto another node or wall to connect · Arrows move · Delete removes its walls";
        [TextArea] public string roadNode = "Road node at ({0:0.0}, {1:0.0}), {2}\nDrag an orange handle to bend (Cmd/Ctrl: break it from the other road) · Drag onto another road or its node to connect · Arrows move · Delete removes its roads";
        [TextArea] public string road = "Road: {0:0.00} m long, {1:0.0} m wide\nDelete removes it";
        [TextArea] public string door = "Door: {0}, {1:0.0} × {2:0.0} m\n←/→ slide · ↑/↓ height · [ ] width · T open/close · H hinge side · J swing · Delete";
        [TextArea] public string window = "Window: {0:0.0} × {1:0.0} m, sill {2:0.0} m\n←/→ slide · ↑/↓ sill · +/- height · [ ] width · Delete";
        [TextArea] public string placedObject = "{0}, {1:0}°, {2}, {3:0.00} m up\nDrag or arrows move · PgUp/PgDn raise/lower · Z/X rotate · +/- scale · Cmd/Ctrl+D duplicate · Delete";
        public string uniformScale = "scale {0:0.00}";
        public string axisScale = "scale {0:0.00} × {1:0.00} × {2:0.00}";
        [TextArea] public string summary = "{0} · {1} · {2}\nNothing selected: arrows pan the camera";
        [Tooltip("Closed, Opening, Open, Closing.")]
        public string[] doorStates = { "Closed", "Opening", "Open", "Closing" };
        public string oneWall = "{0} wall", manyWalls = "{0} walls";
        public string oneRoad = "{0} road", manyRoads = "{0} roads";
        public string oneOpening = "{0} opening", manyOpenings = "{0} openings";
        public string oneObject = "{0} object", manyObjects = "{0} objects";

        [Header("Help")]
        [TextArea] public string selectHelp = "Select: click a wall, opening, road, object or blue node. Drag to move; drop a node on another node or a wall to connect.";
        [TextArea] public string wallHelp = "Wall: click to start, click each corner. Snaps to the grid, straight along it; hold Shift for any angle. Ending on a wall connects and ends the chain. Esc or right-click stops.";
        [TextArea] public string windowHelp = "Window: hover a wall and click to cut a window.";
        [TextArea] public string doorHelp = "Door: hover a wall and click to place a door.";
        [TextArea] public string roadHelp = "Road: click to start, click each point; the road curves smoothly through them. Snaps to the grid; hold Shift for a straight road. Ending on a road connects to it and ends the chain; roads can't cross without meeting. Roads and walls never share a node. Esc or right-click stops.";
        [TextArea] public string trackHelp = "Track: click roads in driving order until they close a loop, then name it; driving follows that order. Click a track's name to select it, then click its roads to move the start line. Open tracks are red.";
        [TextArea] public string roomHelp = "Room: click a space the walls enclose to name it; it needs a door. Click a room to rename or delete it. Red nodes are wall ends that leave a gap.";
        [TextArea] public string objectHelp = "Object: pick from the catalog, click to place. Z/X turn the next one. Wall-hugging items snap flush to walls; Shift places freely.";
        [TextArea] public string cameraHelp = "Camera: right-drag or Alt+drag orbit · scroll zoom · Shift+scroll, WASD or middle-drag pan · Q/E rotate · R/F zoom · Cmd/Ctrl+Z undo (+Shift redo)";

        [Header("Measurements")]
        public string length = "{0:0.00} m";
        public string lengthAndAngle = "{0:0.00} m · {1:0}°";

        public string Tool(BuildTool t) => Pick(tools, (int)t, t.ToString());

        public string Help(BuildTool t) => (t switch
        {
            BuildTool.Select => selectHelp,
            BuildTool.Wall => wallHelp,
            BuildTool.Window => windowHelp,
            BuildTool.Door => doorHelp,
            BuildTool.Room => roomHelp,
            BuildTool.Road => roadHelp,
            BuildTool.Track => trackHelp,
            _ => objectHelp,
        }) + "\n" + cameraHelp;

        public string Measure(Measurement m) => float.IsNaN(m.Angle) ? string.Format(length, m.Length) : string.Format(lengthAndAngle, m.Length, m.Angle);

        public string Label(RoomLabel r) => string.Format(r.Open ? openRoomLabel : roomLabel, r.Name);

        public string Label(TrackLabel t) => string.Format(t.Open ? openTrackLabel : trackLabel, t.Name);

        public string Name(Placeable p) => string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName;

        // What the panel shows about the current selection, or a summary of the layout when nothing is selected.
        public string Selection(BuildModeController c)
        {
            var s = c.Selection;
            var view = c.View;
            var l = view.Layout;
            if (s.IsNone && c.PendingRoom != null) return pendingRoom;
            if (s.IsNone && c.PendingRoute.Count > 0)
                return l.CheckTrackRoute(c.PendingRoute) == null ? pendingTrack : string.Format(pendingRoute, Count(c.PendingRoute.Count, oneRoad, manyRoads));
            switch (s.Kind)
            {
                case SelectionKind.Track:
                    var t = l.Tracks.FirstOrDefault(x => x.Id == s.Id);
                    if (t == null) return "";
                    return string.Format(track, t.Name, l.LapLength(t) is { } lap ? string.Format(closedTrack, lap) : openTrack);
                case SelectionKind.Room:
                    var r = l.Rooms.FirstOrDefault(x => x.Id == s.Id);
                    if (r == null) return "";
                    var space = l.SpaceOf(r);
                    return string.Format(room, r.Name, space == null ? openRoom : string.Format(closedRoom, Count(space.Doors.Count, oneDoor, manyDoors)));
                case SelectionKind.Wall:
                    var w = l.Walls.FirstOrDefault(x => x.Id == s.Id);
                    return w == null ? "" : string.Format(wall, w.Length, w.Height, w.Thickness);
                case SelectionKind.Road:
                    var rd = l.Roads.FirstOrDefault(x => x.Id == s.Id);
                    return rd == null ? "" : string.Format(road, rd.Length, rd.Width);
                case SelectionKind.Node:
                    var n = l.Nodes.FirstOrDefault(x => x.Id == s.Id);
                    if (n == null) return "";
                    int roads = l.RoadsAt(n).Count();
                    return roads > 0
                        ? string.Format(roadNode, n.Position.x, n.Position.y, Count(roads, oneRoad, manyRoads))
                        : string.Format(node, n.Position.x, n.Position.y, Count(l.WallsAt(n).Count(), oneWall, manyWalls));
                case SelectionKind.Opening:
                    var o = l.Walls.SelectMany(x => x.Openings).FirstOrDefault(x => x.Id == s.Id);
                    if (o == null) return "";
                    return o.Kind == OpeningKind.Door
                        ? string.Format(door, Pick(doorStates, (int)view.GetDoorState(o.Id), view.GetDoorState(o.Id).ToString()), o.Shape.Width, o.Shape.Height)
                        : string.Format(window, o.Shape.Width, o.Shape.Height, o.Shape.Sill);
                case SelectionKind.PlacedObject:
                    var po = l.Objects.FirstOrDefault(x => x.Id == s.Id);
                    if (po == null) return "";
                    var item = view.Catalog ? view.Catalog.Find(po.PlaceableId) : null;
                    return string.Format(placedObject, item != null ? Name(item) : po.PlaceableId, po.Rotation, Scale(po.Scale), po.Elevation);
                default:
                    var all = view.History.Committed;
                    return string.Format(summary,
                        Count(all.Walls.Count, oneWall, manyWalls),
                        Count(all.Walls.Sum(x => x.Openings.Count), oneOpening, manyOpenings),
                        Count(all.Objects.Count, oneObject, manyObjects));
            }
        }

        string Scale(Vector3 s) =>
            Mathf.Approximately(s.x, s.y) && Mathf.Approximately(s.y, s.z) ? string.Format(uniformScale, s.x) : string.Format(axisScale, s.x, s.y, s.z);

        static string Count(int n, string one, string many) => string.Format(n == 1 ? one : many, n);

        static string Pick(string[] names, int i, string fallback) => names != null && i < names.Length && !string.IsNullOrEmpty(names[i]) ? names[i] : fallback;
    }
}
