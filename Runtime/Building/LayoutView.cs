using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Handyman
{
    public enum DoorState { Closed, Opening, Open, Closing }

    // Shows a layout in the scene and keeps it in sync. Each edit rebuilds only the walls whose shape changed
    // (an edited wall, or one whose junction moved) and the roads and junctions that changed, and moves only the placed objects it moved, in place, so their GameObjects and
    // any state on them survive. Layout coordinates are this transform's local XZ plane.
    [DisallowMultipleComponent]
    public sealed class LayoutView : MonoBehaviour
    {
        public const float DoorSeconds = 0.25f;
        // Placed-object data naming the clip its legacy Animation component plays.
        public const string AnimationKey = "animation";

        [SerializeField] WallStyle defaultStyle;
        [SerializeField] List<WallStyle> styles = new();
        [SerializeField] RoadStyle defaultRoadStyle;
        [SerializeField] List<RoadStyle> roadStyles = new();
        [SerializeField] float roadHeight = 0.02f;
        [SerializeField] Catalog catalog;

        LayoutHistory history;
        Transform built;
        readonly Dictionary<string, BuiltWall> walls = new();
        readonly Dictionary<string, BuiltRoad> roads = new();
        readonly Dictionary<string, BuiltRoad> junctions = new();
        readonly Dictionary<string, BuiltRoad> tracks = new();
        readonly Dictionary<string, GameObject> openings = new();
        readonly Dictionary<string, BuiltObject> objects = new();
        readonly Dictionary<string, Door> doors = new();
        static Material fallback;

        sealed class BuiltWall
        {
            public GameObject go;
            public string signature;
            public readonly List<Mesh> meshes = new();
            public readonly List<string> openingIds = new();
        }

        sealed class BuiltRoad
        {
            public GameObject go;
            public string signature;
            public readonly List<Mesh> meshes = new();
        }

        sealed class BuiltObject
        {
            public GameObject go;
            public string placeableId;
            public (Vector2, float, float, Vector3) pose;
        }

        sealed class Door
        {
            public DoorState state;
            public float t;
            public float openAngle;
            public Transform pivot;
            public Collider blocker;
        }

        // After every sync, once the scene matches the layout.
        public event Action Rebuilt;
        public event Action<string, DoorState> DoorStateChanged;
        // A wall, opening, road, junction, track or placed object was just built. Attach your own components here.
        public event Action<LayoutElement> Spawned;
        // A wall, opening, road, junction, track or placed object is about to be destroyed.
        public event Action<LayoutElement> Despawning;

        public WallStyle DefaultStyle { get => defaultStyle; set { defaultStyle = value; Rebuild(); } }
        public List<WallStyle> Styles => styles;
        public RoadStyle DefaultRoadStyle { get => defaultRoadStyle; set { defaultRoadStyle = value; Rebuild(); } }
        public List<RoadStyle> RoadStyles => roadStyles;
        public float RoadHeight { get => roadHeight; set { roadHeight = value; Rebuild(); } }
        public Catalog Catalog { get => catalog; set { catalog = value; Rebuild(); } }

        public LayoutHistory History
        {
            get { if (history == null) Use(new LayoutHistory()); return history; }
        }

        public Layout Layout => History.Layout;

        public void Use(LayoutHistory h)
        {
            if (history != null) history.Changed -= Sync;
            history = h ?? throw new ArgumentNullException(nameof(h));
            history.Changed += Sync;
            Sync();
        }

        public string Save(bool pretty = true) => LayoutJson.ToJson(Layout, pretty);

        // Replaces the layout and starts a fresh undo history from it. Door states reset to closed. A file this view
        // can't show (an unknown style or placeable) throws LayoutException and leaves the current layout in place.
        public void Load(string json)
        {
            var layout = LayoutJson.FromJson(json);
            foreach (var w in layout.Walls) StyleFor(w);
            foreach (var r in layout.Roads) StyleFor(r);
            foreach (var o in layout.Objects) PlaceableFor(o);
            RemoveAll();
            doors.Clear();
            Use(new LayoutHistory(layout));
        }

        public WallStyle StyleFor(Wall w)
        {
            if (string.IsNullOrEmpty(w.StyleId) || (defaultStyle && defaultStyle.id == w.StyleId)) return defaultStyle;
            return styles.FirstOrDefault(s => s && s.id == w.StyleId) ?? throw new LayoutException($"Wall \"{w.Id}\" uses unknown style \"{w.StyleId}\"");
        }

        public RoadStyle StyleFor(Road r)
        {
            if (string.IsNullOrEmpty(r.StyleId) || (defaultRoadStyle && defaultRoadStyle.id == r.StyleId)) return defaultRoadStyle;
            return roadStyles.FirstOrDefault(s => s && s.id == r.StyleId) ?? throw new LayoutException($"Road \"{r.Id}\" uses unknown road style \"{r.StyleId}\"");
        }

        // The GameObject currently showing a wall, opening, road, junction (by its node's id), track or placed object, or null.
        public GameObject GetInstance(string id)
        {
            _ = History;
            if (walls.TryGetValue(id, out var w)) return w.go;
            if (roads.TryGetValue(id, out var r)) return r.go;
            if (junctions.TryGetValue(id, out var j)) return j.go;
            if (tracks.TryGetValue(id, out var t)) return t.go;
            if (openings.TryGetValue(id, out var o)) return o;
            return objects.TryGetValue(id, out var p) ? p.go : null;
        }

        // The clips a placed object's legacy Animation component can play; empty when it has none.
        public string[] GetAnimations(string objectId)
        {
            var anim = AnimationOf(objectId);
            return anim ? anim.Cast<AnimationState>().Select(s => s.name).ToArray() : Array.Empty<string>();
        }

        // The clip a placed object plays: its "animation" data when the Animation has that clip, else the default clip.
        public string GetAnimation(string objectId)
        {
            var anim = AnimationOf(objectId);
            if (!anim) return null;
            return Layout.GetObject(objectId).Data.TryGetValue(AnimationKey, out var clip) && anim.GetClip(clip) ? clip : anim.clip ? anim.clip.name : null;
        }

        Animation AnimationOf(string objectId) => GetInstance(objectId) is { } go ? go.GetComponentInChildren<Animation>() : null;

        void Animate(string objectId)
        {
            var clip = GetAnimation(objectId);
            var anim = AnimationOf(objectId);
            if (clip != null && !anim.IsPlaying(clip)) anim.CrossFade(clip);
        }

        // ---------- doors ----------

        public DoorState GetDoorState(string doorId) => DoorFor(doorId).state;

        public void OpenDoor(string doorId)
        {
            var d = DoorFor(doorId);
            if (d.state is DoorState.Open or DoorState.Opening) return;
            SetState(doorId, d, DoorState.Opening);
        }

        // Blocks passage again immediately; check the doorway is clear before calling.
        public void CloseDoor(string doorId)
        {
            var d = DoorFor(doorId);
            if (d.state is DoorState.Closed or DoorState.Closing) return;
            d.blocker.enabled = true;
            SetState(doorId, d, DoorState.Closing);
        }

        public void ToggleDoor(string doorId)
        {
            if (DoorFor(doorId).state is DoorState.Open or DoorState.Opening) CloseDoor(doorId);
            else OpenDoor(doorId);
        }

        Door DoorFor(string id)
        {
            _ = History;
            return doors.TryGetValue(id, out var d) ? d : throw new LayoutException($"No door \"{id}\"");
        }

        void SetState(string id, Door d, DoorState s)
        {
            d.state = s;
            DoorStateChanged?.Invoke(id, s);
        }

        void Update() => StepDoors(Time.deltaTime);

        internal void StepDoors(float dt)
        {
            foreach (var (id, d) in doors)
            {
                float target = d.state is DoorState.Opening or DoorState.Open ? 1 : 0;
                d.t = Mathf.MoveTowards(d.t, target, dt / DoorSeconds);
                d.pivot.localRotation = Quaternion.Euler(0, d.openAngle * d.t, 0);
                if (d.state == DoorState.Opening && d.t >= 1) { d.blocker.enabled = false; SetState(id, d, DoorState.Open); }
                else if (d.state == DoorState.Closing && d.t <= 0) SetState(id, d, DoorState.Closed);
            }
        }

        // ---------- building ----------

        void OnDestroy()
        {
            if (history != null) history.Changed -= Sync;
            foreach (var w in walls.Values) foreach (var m in w.meshes) Kill(m);
            foreach (var r in roads.Values.Concat(junctions.Values).Concat(tracks.Values)) foreach (var m in r.meshes) Kill(m);
        }

        // Rebuilds everything from scratch, e.g. after changing a style's materials.
        public void Rebuild()
        {
            if (history == null) return;
            RemoveAll();
            Sync();
        }

        void RemoveAll()
        {
            foreach (var id in walls.Keys.ToList()) RemoveWall(id);
            foreach (var id in roads.Keys.ToList()) RemoveRoad(roads, id);
            foreach (var id in junctions.Keys.ToList()) RemoveRoad(junctions, id);
            foreach (var id in tracks.Keys.ToList()) RemoveRoad(tracks, id);
            foreach (var id in objects.Keys.ToList()) RemoveObject(id);
        }

        void Sync()
        {
            if (history == null) return;
            if (!built)
            {
                built = new GameObject("Built").transform;
                built.SetParent(transform, false);
            }
            var layout = history.Layout;
            var styleOf = layout.Walls.ToDictionary(w => w.Id, StyleFor);
            var roadStyleOf = layout.Roads.ToDictionary(r => r.Id, StyleFor);
            var placeableOf = layout.Objects.ToDictionary(o => o.Id, PlaceableFor);
            var previous = new Dictionary<string, Door>(doors);
            doors.Clear();

            foreach (var w in layout.Walls)
            {
                var style = styleOf[w.Id];
                var signature = Signature(layout, w, style);
                if (walls.TryGetValue(w.Id, out var b) && b.signature == signature)
                {
                    foreach (var id in b.openingIds) if (previous.TryGetValue(id, out var d)) doors[id] = d;
                    continue;
                }
                if (b != null) RemoveWall(w.Id);
                walls[w.Id] = BuildWall(layout, w, style, signature, previous);
            }
            var liveWalls = new HashSet<string>(layout.Walls.Select(w => w.Id));
            foreach (var id in walls.Keys.Where(id => !liveWalls.Contains(id)).ToList()) RemoveWall(id);

            foreach (var r in layout.Roads)
            {
                var style = roadStyleOf[r.Id];
                float trim0 = LayoutGeometry.Trim(layout, r, r.Start), trim1 = LayoutGeometry.Trim(layout, r, r.End);
                var signature = Signature(r, style) + "|" + Signature(trim0, trim1);
                if (roads.TryGetValue(r.Id, out var b))
                {
                    if (b.signature == signature) continue;
                    RemoveRoad(roads, r.Id);
                }
                roads[r.Id] = BuildRoad(r, style, signature, trim0, trim1);
            }
            var liveRoads = new HashSet<string>(layout.Roads.Select(r => r.Id));
            foreach (var id in roads.Keys.Where(id => !liveRoads.Contains(id)).ToList()) RemoveRoad(roads, id);

            var liveJunctions = new HashSet<string>();
            foreach (var n in layout.Nodes)
            {
                var outline = LayoutGeometry.Junction(layout, n);
                if (outline.Count < 3) continue;
                liveJunctions.Add(n.Id);
                var style = roadStyleOf[layout.RoadsAt(n).OrderByDescending(r => r.Width).First().Id];
                var signature = Signature(new[] { n.Position }.Concat(outline).SelectMany(p => new[] { p.x, p.y }).ToArray()) + "|" + Hash(style);
                if (junctions.TryGetValue(n.Id, out var b))
                {
                    if (b.signature == signature) continue;
                    RemoveRoad(junctions, n.Id);
                }
                junctions[n.Id] = BuildJunction(n, outline, style, signature);
            }
            foreach (var id in junctions.Keys.Where(id => !liveJunctions.Contains(id)).ToList()) RemoveRoad(junctions, id);

            var liveTracks = new HashSet<string>();
            foreach (var t in layout.Tracks)
            {
                if (layout.PointAlong(t, 0) is not { } start || layout.PointAlong(t, ArrowAhead) is not { } ahead) continue;
                liveTracks.Add(t.Id);
                var style = roadStyleOf[start.road.Id];
                var signature = Signature(start.point.x, start.point.y, start.forward.x, start.forward.y, start.road.Width, ahead.point.x, ahead.point.y, ahead.forward.x, ahead.forward.y, ahead.road.Width) + "|" + Hash(style);
                if (tracks.TryGetValue(t.Id, out var b))
                {
                    if (b.signature == signature) continue;
                    RemoveRoad(tracks, t.Id);
                }
                tracks[t.Id] = BuildTrack(t, start, ahead, style, signature);
            }
            foreach (var id in tracks.Keys.Where(id => !liveTracks.Contains(id)).ToList()) RemoveRoad(tracks, id);

            foreach (var o in layout.Objects)
            {
                var p = placeableOf[o.Id];
                if (objects.TryGetValue(o.Id, out var b) && b.placeableId == o.PlaceableId)
                {
                    if (b.pose != PoseOf(o)) Pose(b, o, p);
                }
                else
                {
                    if (b != null) RemoveObject(o.Id);
                    objects[o.Id] = BuildObject(o, p);
                }
                Animate(o.Id);
            }
            var liveObjects = new HashSet<string>(layout.Objects.Select(o => o.Id));
            foreach (var id in objects.Keys.Where(id => !liveObjects.Contains(id)).ToList()) RemoveObject(id);

            Rebuilt?.Invoke();
        }

        // Everything a wall's GameObject is built from. Junction extensions come through SolidPieces.
        static string Signature(Layout layout, Wall w, WallStyle style)
        {
            var s = new StringBuilder();
            void F(float f) => s.Append(f.ToString("R", CultureInfo.InvariantCulture)).Append(',');
            F(w.Start.Position.x); F(w.Start.Position.y); F(w.End.Position.x); F(w.End.Position.y);
            F(w.Thickness); F(w.Height);
            s.Append(style ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(style) : 0).Append('|');
            foreach (var r in LayoutGeometry.SolidPieces(layout, w)) { F(r.x); F(r.y); F(r.width); F(r.height); }
            foreach (var o in w.Openings)
            {
                s.Append('|').Append(o.Id).Append(o.Kind).Append(o.Shape.HingeAtEnd).Append(o.Shape.SwingFlipped);
                F(o.Shape.Offset); F(o.Shape.Width); F(o.Shape.Height); F(o.Shape.Sill);
            }
            return s.ToString();
        }

        BuiltWall BuildWall(Layout layout, Wall w, WallStyle style, string signature, Dictionary<string, Door> previous)
        {
            var b = new BuiltWall { signature = signature };
            var t = Child(built, w.Id, LayoutElementKind.Wall);
            b.go = t.gameObject;
            t.localPosition = new Vector3(w.Start.Position.x, 0, w.Start.Position.y);
            t.localRotation = Quaternion.LookRotation(new Vector3(w.Direction.x, 0, w.Direction.y));

            var mesh = new BoxMesh();
            foreach (var r in LayoutGeometry.SolidPieces(layout, w))
            {
                Vector3 c = new(0, r.center.y, r.center.x), s = new(w.Thickness, r.height, r.width);
                mesh.Add(c, s);
                AddBox(t.gameObject, c, s);
            }
            Render(t.gameObject, mesh, w.Id, b.meshes, Mat(style ? style.wall : null));

            foreach (var o in w.Openings)
            {
                var ot = Child(t, o.Id, LayoutElementKind.Opening);
                openings[o.Id] = ot.gameObject;
                b.openingIds.Add(o.Id);
                float mid = o.Shape.Offset + o.Shape.Width / 2;
                Vector3 hole = new(0, o.Bottom + o.Shape.Height / 2, mid), holeSize = new(w.Thickness, o.Shape.Height, o.Shape.Width);
                if (o.Kind == OpeningKind.Window && style && style.windowPrefab)
                {
                    Fit(style.windowPrefab, ot, hole, holeSize, keepDepth: false, mirror: false);
                    AddBox(ot.gameObject, hole, holeSize);
                }
                else if (o.Kind == OpeningKind.Window)
                {
                    var m = new BoxMesh();
                    m.Add(hole, new Vector3(w.Thickness * 0.25f, o.Shape.Height, o.Shape.Width), 0);
                    m.Add(new Vector3(0, o.Shape.Sill + 0.03f, mid), new Vector3(w.Thickness + 0.08f, 0.06f, o.Shape.Width + 0.08f), 1);
                    Render(ot.gameObject, m, o.Id, b.meshes, Mat(style ? style.glass : null), Mat(style ? style.sill : null));
                    AddBox(ot.gameObject, hole, holeSize);
                }
                else BuildDoor(o, ot, hole, holeSize, style, previous, b.meshes);
            }

            Spawned?.Invoke(t.GetComponent<LayoutElement>());
            foreach (var id in b.openingIds) Spawned?.Invoke(openings[id].GetComponent<LayoutElement>());
            return b;
        }

        void BuildDoor(Opening o, Transform ot, Vector3 hole, Vector3 holeSize, WallStyle style, Dictionary<string, Door> previous, List<Mesh> meshes)
        {
            AddBox(ot.gameObject, hole, holeSize).isTrigger = true; // lets raycasts find an open door
            var blocker = AddBox(ot.gameObject, hole, holeSize);

            var pivot = new GameObject("Hinge").transform;
            pivot.SetParent(ot, false);
            pivot.localPosition = new Vector3(0, 0, o.Shape.HingeAtEnd ? o.Shape.Offset + o.Shape.Width : o.Shape.Offset);
            Vector3 leaf = new(0, o.Shape.Height / 2, (o.Shape.HingeAtEnd ? -1 : 1) * o.Shape.Width / 2);
            if (style && style.doorFramePrefab) Fit(style.doorFramePrefab, ot, hole, holeSize, keepDepth: false, mirror: false);
            if (style && style.doorPrefab)
                Fit(style.doorPrefab, pivot, leaf, new Vector3(holeSize.x, o.Shape.Height - 0.01f, o.Shape.Width - 0.02f), keepDepth: true, mirror: o.Shape.HingeAtEnd);
            else
            {
                var panel = new GameObject("Panel");
                panel.transform.SetParent(pivot, false);
                var m = new BoxMesh();
                m.Add(leaf, new Vector3(0.05f, o.Shape.Height - 0.01f, o.Shape.Width - 0.02f));
                Render(panel, m, o.Id, meshes, Mat(style ? style.door : null));
            }

            var d = previous.TryGetValue(o.Id, out var old) ? old : new Door();
            d.pivot = pivot;
            d.blocker = blocker;
            d.openAngle = (o.Shape.HingeAtEnd ? -90 : 90) * (o.Shape.SwingFlipped ? -1 : 1);
            blocker.enabled = d.state != DoorState.Open;
            pivot.localRotation = Quaternion.Euler(0, d.openAngle * d.t, 0);
            doors[o.Id] = d;
        }

        void RemoveWall(string id)
        {
            var b = walls[id];
            walls.Remove(id);
            foreach (var o in b.openingIds)
            {
                if (openings.TryGetValue(o, out var go) && go) Despawning?.Invoke(go.GetComponent<LayoutElement>());
                openings.Remove(o);
            }
            if (b.go) Despawning?.Invoke(b.go.GetComponent<LayoutElement>());
            Discard(b.go);
            foreach (var m in b.meshes) Kill(m);
        }

        const float Paint = 0.005f, Kerb = 0.3f, Line = 0.15f, Dash = 1.5f;

        static string Signature(Road r, RoadStyle style) =>
            Signature(r.Start.Position.x, r.Start.Position.y, r.End.Position.x, r.End.Position.y, r.Width, r.StartHandle.x, r.StartHandle.y, r.EndHandle.x, r.EndHandle.y)
            + "|" + Hash(style);

        static string Signature(params float[] values) => string.Join(",", values.Select(f => f.ToString("R", CultureInfo.InvariantCulture)));

        static int Hash(RoadStyle style) => style ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(style) : 0;

        // A flat surface along the road's curve with a dashed centre line and a strip along each edge, all within its
        // width, and a mesh collider on the surface. It stops `trim0` and `trim1` metres short of its ends for junctions.
        BuiltRoad BuildRoad(Road r, RoadStyle style, string signature, float trim0, float trim1)
        {
            var b = new BuiltRoad { signature = signature };
            var t = Child(built, r.Id, LayoutElementKind.Road);
            b.go = t.gameObject;

            var line = LayoutGeometry.Centreline(r);
            float start = trim0, end = Mathf.Max(start, line[^1].s - trim1), kerb = Mathf.Min(Kerb, r.Width / 4), paintY = roadHeight + Paint;

            // From `from` to `to` metres along the road, between `x0` and `x1` metres left of its centre line.
            void Strip(BoxMesh m, float from, float to, float x0, float x1, float y, int submesh)
            {
                var a = new List<Vector3>();
                var c = new List<Vector3>();
                void At((Vector2 p, Vector2 n) q) { a.Add(new Vector3(q.p.x + q.n.x * x0, y, q.p.y + q.n.y * x0)); c.Add(new Vector3(q.p.x + q.n.x * x1, y, q.p.y + q.n.y * x1)); }
                At(LayoutGeometry.At(line, from));
                foreach (var (p, n, s) in line) if (s > from && s < to) At((p, n));
                At(LayoutGeometry.At(line, to));
                m.Strip(a, c, submesh);
            }

            var mesh = new BoxMesh();
            Strip(mesh, start, end, -r.Width / 2, r.Width / 2, roadHeight, 0);
            float half = Mathf.Min(Line, r.Width / 10) / 2;
            for (float d = start + Dash / 2; d < end; d += Dash * 2) Strip(mesh, d, Mathf.Min(d + Dash, end), -half, half, paintY, 1);
            Strip(mesh, start, end, -r.Width / 2, -r.Width / 2 + kerb, paintY, 2);
            Strip(mesh, start, end, r.Width / 2 - kerb, r.Width / 2, paintY, 2);
            Render(t.gameObject, mesh, r.Id, b.meshes, Mat(style ? style.surface : null), Mat(style ? style.markings : null), Mat(style ? style.kerbs : null));

            var surface = new BoxMesh();
            Strip(surface, start, end, -r.Width / 2, r.Width / 2, roadHeight, 0);
            AddSurfaceCollider(t.gameObject, surface, r.Id, b.meshes, style);

            Spawned?.Invoke(t.GetComponent<LayoutElement>());
            return b;
        }

        // A flat surface filling the outline around a node where roads meet, with the widest road's surface material
        // and a mesh collider. No markings cross it.
        BuiltRoad BuildJunction(Node n, List<Vector2> outline, RoadStyle style, string signature)
        {
            var b = new BuiltRoad { signature = signature };
            var t = Child(built, n.Id, LayoutElementKind.Junction);
            b.go = t.gameObject;
            var mesh = new BoxMesh();
            mesh.Fan(new Vector3(n.Position.x, roadHeight, n.Position.y), outline.Select(p => new Vector3(p.x, roadHeight, p.y)).ToList());
            Render(t.gameObject, mesh, n.Id, b.meshes, Mat(style ? style.surface : null));
            AddSurfaceCollider(t.gameObject, mesh, n.Id, b.meshes, style);
            Spawned?.Invoke(t.GetComponent<LayoutElement>());
            return b;
        }

        const float StartLineDepth = 0.6f, ArrowAhead = 3, ArrowLength = 1.6f;

        // A closed track's start line across its road and an arrow just past it in its direction of travel, painted
        // with its road's markings, without a collider. An open track shows nothing.
        BuiltRoad BuildTrack(Track t, (Road road, Vector2 point, Vector2 forward) start, (Road road, Vector2 point, Vector2 forward) ahead, RoadStyle style, string signature)
        {
            var b = new BuiltRoad { signature = signature };
            var go = Child(built, t.Id, LayoutElementKind.Track).gameObject;
            b.go = go;
            float y = roadHeight + 2 * Paint;
            Vector3 V(Vector2 p) => new(p.x, y, p.y);
            var mesh = new BoxMesh();
            Vector2 across = Vector2.Perpendicular(start.forward) * start.road.Width / 2, along = start.forward * StartLineDepth / 2;
            mesh.Strip(new[] { V(start.point - across - along), V(start.point - across + along) }, new[] { V(start.point + across - along), V(start.point + across + along) });
            Vector2 side = Vector2.Perpendicular(ahead.forward) * Mathf.Min(ahead.road.Width / 4, 1), f = ahead.forward * ArrowLength / 2;
            mesh.Fan(V(ahead.point), new[] { V(ahead.point + f), V(ahead.point - f + side), V(ahead.point - f - side) });
            Render(go, mesh, t.Id, b.meshes, Mat(style ? style.markings : null));
            Spawned?.Invoke(go.GetComponent<LayoutElement>());
            return b;
        }

        static void AddSurfaceCollider(GameObject go, BoxMesh surface, string id, List<Mesh> meshes, RoadStyle style)
        {
            var collision = surface.ToMesh(id + " Collider");
            meshes.Add(collision);
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = collision;
            collider.sharedMaterial = style ? style.physicsMaterial : null;
        }

        void RemoveRoad(Dictionary<string, BuiltRoad> from, string id)
        {
            var b = from[id];
            from.Remove(id);
            if (b.go) Despawning?.Invoke(b.go.GetComponent<LayoutElement>());
            Discard(b.go);
            foreach (var m in b.meshes) Kill(m);
        }

        Placeable PlaceableFor(PlacedObject o)
        {
            var p = (catalog ? catalog.Find(o.PlaceableId) : null) ?? throw new LayoutException($"Placeable \"{o.PlaceableId}\" is not in the catalog");
            return p.prefab ? p : throw new LayoutException($"Placeable \"{p.id}\" has no prefab");
        }

        BuiltObject BuildObject(PlacedObject o, Placeable p)
        {
            var go = Instantiate(p.prefab, built, false);
            go.name = o.Id;
            var b = new BuiltObject { go = go, placeableId = o.PlaceableId };
            Pose(b, o, p);
            var el = go.AddComponent<LayoutElement>();
            el.Kind = LayoutElementKind.PlacedObject;
            el.Id = o.Id;
            if (!go.GetComponentInChildren<Collider>())
            {
                // The box is in the instance's space, which carries the prefab root's scale; undo it so the box is p.size.
                var s = p.prefab.transform.localScale;
                var unscale = new Vector3(1 / s.x, 1 / s.y, 1 / s.z);
                AddBox(go, Vector3.Scale(new Vector3(0, p.size.y / 2, 0), unscale), Vector3.Scale(p.size, unscale));
            }
            Spawned?.Invoke(el);
            return b;
        }

        static (Vector2, float, float, Vector3) PoseOf(PlacedObject o) => (o.Position, o.Elevation, o.Rotation, o.Scale);

        // Puts it where the layout has it, at rest.
        static void Pose(BuiltObject b, PlacedObject o, Placeable p)
        {
            var t = b.go.transform;
            t.localPosition = new Vector3(o.Position.x, o.Elevation, o.Position.y);
            t.localRotation = Quaternion.Euler(0, o.Rotation, 0);
            t.localScale = Vector3.Scale(p.prefab.transform.localScale, o.Scale);
            foreach (var body in b.go.GetComponentsInChildren<Rigidbody>())
            {
                if (body.isKinematic) continue;
                body.position = body.transform.position;
                body.rotation = body.transform.rotation;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
            }
            b.pose = PoseOf(o);
        }

        // Puts every placed object back where the layout has it and stops its rigidbodies, undoing whatever driving
        // or physics moved it. Build mode calls it on entering.
        public void ResetObjects()
        {
            if (history == null) return;
            foreach (var o in Layout.Objects) Pose(objects[o.Id], o, PlaceableFor(o));
        }

        void RemoveObject(string id)
        {
            var b = objects[id];
            objects.Remove(id);
            if (b.go) Despawning?.Invoke(b.go.GetComponent<LayoutElement>());
            Discard(b.go);
        }

        // Instantiates a model so its renderers' bounds fill `size` around `center`. Sizes are in wall space
        // (X through the wall, Z along it); the model's own X runs along the wall. `keepDepth` keeps the model's
        // own depth unless it's thicker than the wall; `mirror` flips it along the wall.
        static void Fit(GameObject prefab, Transform parent, Vector3 center, Vector3 size, bool keepDepth, bool mirror)
        {
            var holder = new GameObject(prefab.name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = center;
            holder.localRotation = Quaternion.Euler(0, -90, 0);
            var go = Instantiate(prefab, holder, false);

            var bounds = new Bounds();
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var toHolder = holder.worldToLocalMatrix * r.transform.localToWorldMatrix;
                var lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = toHolder.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one));
                    if (any) bounds.Encapsulate(corner); else { bounds = new Bounds(corner, Vector3.zero); any = true; }
                }
            }
            if (!any) return;

            static float Ratio(float target, float actual) => actual > 1e-4f ? target / actual : 1;
            // Model X runs along the wall (wall Z), model Z through it (wall X).
            float depth = Ratio(size.x, bounds.size.z);
            var scale = new Vector3(Ratio(size.z, bounds.size.x), Ratio(size.y, bounds.size.y), keepDepth ? Mathf.Min(1, depth) : depth);
            if (mirror) scale.x = -scale.x;
            go.transform.localPosition -= bounds.center;
            holder.localScale = scale;
        }

        static Transform Child(Transform parent, string id, LayoutElementKind kind)
        {
            var go = new GameObject(id);
            go.transform.SetParent(parent, false);
            var el = go.AddComponent<LayoutElement>();
            el.Kind = kind;
            el.Id = id;
            return go.transform;
        }

        static BoxCollider AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            return c;
        }

        static void Render(GameObject go, BoxMesh m, string name, List<Mesh> meshes, params Material[] mats)
        {
            var mesh = m.ToMesh(name);
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        // A style with no material falls back to the active render pipeline's default material.
        static Material Mat(Material m)
        {
            if (m) return m;
            if (!fallback)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallback = probe.GetComponent<Renderer>().sharedMaterial;
                Kill(probe);
            }
            return fallback;
        }

        // Deactivates first so a deferred Destroy in Play mode can't be hit by raycasts or found this frame.
        static void Discard(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            Kill(go);
        }

        static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
