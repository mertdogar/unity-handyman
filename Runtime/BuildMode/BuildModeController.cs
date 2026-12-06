using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Handyman
{
    public enum BuildTool { Select, Wall, Window, Door, Object, Room, Road, Track }
    public enum SelectionKind { None, Wall, Opening, Node, PlacedObject, Room, Road, Track }

    public readonly struct Selection : IEquatable<Selection>
    {
        public readonly SelectionKind Kind;
        public readonly string Id;
        public Selection(SelectionKind kind, string id) { Kind = kind; Id = id; }
        public static readonly Selection None = default;
        public bool IsNone => Kind == SelectionKind.None;
        public bool Equals(Selection o) => Kind == o.Kind && Id == o.Id;
        public override bool Equals(object o) => o is Selection s && Equals(s);
        public override int GetHashCode() => HashCode.Combine(Kind, Id);
    }

    // A dimension to show beside the layout, at a world position. BuildModeText.Measure turns it into words.
    public readonly struct Measurement
    {
        public readonly Vector3 World;
        public readonly float Length;
        // Degrees from the layout's +X axis, or NaN when no angle is shown.
        public readonly float Angle;
        public Measurement(Vector3 world, float length, float angle = float.NaN) { World = world; Length = length; Angle = angle; }
    }

    // A room's name to show over the scene. Open: the walls no longer enclose its point.
    public readonly struct RoomLabel
    {
        public readonly Vector3 World;
        public readonly string RoomId, Name;
        public readonly bool Open;
        public RoomLabel(Vector3 world, string roomId, string name, bool open) { World = world; RoomId = roomId; Name = name; Open = open; }
    }

    // A track's name to show over its start line. Open: its roads no longer form a loop.
    public readonly struct TrackLabel
    {
        public readonly Vector3 World;
        public readonly string TrackId, Name;
        public readonly bool Open;
        public TrackLabel(Vector3 world, string trackId, string name, bool open) { World = world; TrackId = trackId; Name = name; Open = open; }
    }

    // Build mode: turns pointer and keyboard input into layout commands on a LayoutView. It never touches
    // your player or camera; listen to Entered and Exited to switch them.
    [DisallowMultipleComponent]
    public sealed class BuildModeController : MonoBehaviour
    {
        [SerializeField] LayoutView view;
        [SerializeField] Camera viewCamera;
        [Tooltip("Optional. Enabled and driven while in Build mode.")]
        [SerializeField] BuildCamera buildCamera;
        [Tooltip("Optional. Defaults to BuildInput.CreateDefaults().")]
        [SerializeField] InputActionAsset actions;
        [Tooltip("Optional. In Walk mode, ToggleDoor opens or closes the nearest door within reach of this transform.")]
        [SerializeField] Transform walker;
        [SerializeField] bool startInBuildMode = true;

        public float grid = 0.5f, fineStep = 0.1f, objectGrid = 0.25f, nodeSnapRadius = 0.35f, doorReach = 2.5f;
        public Color highlight = new(1f, 0.55f, 0.15f), handleColor = new(0.2f, 0.5f, 1f);
        [Tooltip("The floor grid shown in Build mode. Its alpha is the 1 m lines' opacity; finer lines are fainter.")]
        public bool showGrid = true;
        public Color gridColor = new(1, 1, 1, 0.22f);
        [Tooltip("How far from what the camera looks at the grid reaches before it fades out, in metres.")]
        public float gridRadius = 12;
        [Tooltip("Shown when a new wall joins an existing one and the chain ends.")]
        public string joinedWallMessage = "Joined an existing wall; chain ended.";
        [Tooltip("Shown when a new road joins an existing one and the chain ends.")]
        public string joinedRoadMessage = "Joined an existing road; chain ended.";
        [Tooltip("Offer the Room tool. Turn it off for a game without rooms.")]
        public bool rooms = true;
        [Tooltip("Room outlines, and wall ends that leave a gap, while the Room tool is active.")]
        public Color roomColor = new(0.3f, 0.85f, 0.55f), gapColor = new(1f, 0.25f, 0.25f);
        [Tooltip("Offer the Road tool. Turn it off for a game without roads.")]
        public bool roads = true;
        [Tooltip("Offer the Track tool. Turn it off for a game without tracks.")]
        public bool tracks = true;

        // Set these before the controller is enabled, e.g. on an inactive GameObject when adding it from code.
        public LayoutView View { get => view; set => view = value; }
        public BuildCamera BuildCamera { get => buildCamera; set => buildCamera = value; }
        public bool StartInBuildMode { get => startInBuildMode; set => startInBuildMode = value; }
        public bool Active { get; private set; }
        public BuildTool Tool { get; private set; } = BuildTool.Wall;
        public Selection Selection { get; private set; }
        public Placeable ActivePlaceable { get; private set; }
        public string Message { get; private set; } = "";
        public Func<Vector2, bool> IsPointerOverUI = _ => false;
        // Set it so typing in your text fields doesn't trigger Build mode's keys. Pointer input stays live.
        public Func<bool> IsKeyboardTaken = () => false;
        // Called before Build mode removes a room, with its id and the removal. Return true to take over, e.g. to ask
        // first and call the removal on confirm; return false, or leave it unset, to remove it at once.
        public Func<string, Action, bool> ConfirmRemoveRoom;
        public IReadOnlyList<Measurement> Measurements => measurements;
        public IReadOnlyList<RoomLabel> RoomLabels => roomLabels;
        public IReadOnlyList<TrackLabel> TrackLabels => trackLabels;
        // Where the Room tool was clicked in an enclosed space that can become a room; CreateRoom names it.
        public Vector2? PendingRoom { get; private set; }
        // The roads the Track tool has picked so far, in driving order; once they form a closed loop CreateTrack names it.
        public IReadOnlyList<string> PendingRoute => pendingRoute;
        public Camera ViewCamera => Cam;

        public event Action Entered, Exited, StateChanged;

        BuildInput input;
        LayoutHistory History => view.History;
        Layout Layout => view.Layout;
        Camera Cam => viewCamera ? viewCamera : (buildCamera ? buildCamera.Camera : Camera.main);

        Vector2? drawStart;
        Vector2 drawEnd;
        readonly List<Measurement> measurements = new();
        readonly List<RoomLabel> roomLabels = new();
        readonly List<TrackLabel> trackLabels = new();
        readonly List<string> pendingRoute = new();
        IReadOnlyList<Space> spaces;
        Space hoveredSpace;
        MeshRenderer outlineRenderer;
        Mesh outlineMesh;
        internal bool typing; // a text field of BuildModePanel has the keyboard
        MeshRenderer gridRenderer;
        Mesh gridMesh;
        Vector2 gridCenter = new(float.NaN, 0);
        float gridStep, gridBuiltRadius;
        Color gridBuiltColor;
        float placeRotation;
        enum Drag { None, Node, Handle, Wall, Opening, Object }
        Drag drag; bool dragMoved; Vector2 dragOrigin, dragOffset; Vector2 pressScreen; LayoutCommand dragCommand; string dragRoad;

        Transform handles;
        MaterialPropertyBlock block;
        readonly List<Renderer> tinted = new();

        void Awake()
        {
            if (!view) view = GetComponent<LayoutView>();
            input = new BuildInput(actions);
        }

        void OnEnable()
        {
            input.Enable();
            view.Rebuilt += OnRebuilt;
            if (startInBuildMode) Enter(); else Exit();
        }

        void OnDisable()
        {
            input.Disable();
            if (view) view.Rebuilt -= OnRebuilt;
        }

        void OnDestroy()
        {
            if (gridMesh) Destroy(gridMesh);
            if (gridRenderer) Destroy(gridRenderer.sharedMaterial);
            if (outlineMesh) Destroy(outlineMesh);
            if (outlineRenderer) Destroy(outlineRenderer.sharedMaterial);
        }

        // ---------- modes ----------

        public void Enter()
        {
            Active = true;
            view.ResetObjects();
            if (buildCamera)
            {
                buildCamera.enabled = true;
                if (walker) buildCamera.focus = walker.position;
                buildCamera.Apply();
            }
            OnRebuilt();
            Entered?.Invoke();
            Changed();
        }

        public void Exit()
        {
            Active = false;
            drawStart = null;
            EndDrag();
            ClearPreview();
            if (buildCamera) buildCamera.enabled = false;
            measurements.Clear();
            roomLabels.Clear();
            trackLabels.Clear();
            PendingRoom = null;
            pendingRoute.Clear();
            hoveredSpace = null;
            if (gridRenderer) gridRenderer.enabled = false;
            if (outlineRenderer) outlineRenderer.enabled = false;
            OnRebuilt();
            Exited?.Invoke();
            Changed();
        }

        public void SetTool(BuildTool t)
        {
            if ((t == BuildTool.Room && !rooms) || (t == BuildTool.Road && !roads) || (t == BuildTool.Track && !tracks)) return;
            Tool = t;
            drawStart = null;
            PendingRoom = null;
            pendingRoute.Clear();
            EndDrag();
            ClearPreview();
            OnRebuilt();
            Changed();
        }

        public void SetActivePlaceable(Placeable p)
        {
            ActivePlaceable = p;
            Select(Selection.None);
            SetTool(BuildTool.Object);
        }

        public void Select(Selection s)
        {
            Selection = s;
            PendingRoom = null;
            pendingRoute.Clear();
            OnRebuilt();
            Changed();
        }

        public void Undo() { drawStart = null; EndDrag(); previewKey = null; History.Undo(); Changed(); }
        public void Redo() { drawStart = null; EndDrag(); previewKey = null; History.Redo(); Changed(); }

        // Makes the pending enclosed space a room with this name. A refused name stays pending, with the reason in Message.
        public bool CreateRoom(string name)
        {
            if (PendingRoom is not { } at) return false;
            var add = new AddRoom(name, at);
            if (!Run(add)) return false;
            Select(new Selection(SelectionKind.Room, add.RoomId));
            return true;
        }

        public bool RenameSelectedRoom(string name) => Selection.Kind == SelectionKind.Room && Run(new RenameRoom(Selection.Id, name));

        // Makes the pending route a track with this name. A refused name or route stays pending, with the reason in Message.
        public bool CreateTrack(string name)
        {
            if (pendingRoute.Count == 0) return false;
            var add = new AddTrack(name, pendingRoute);
            if (!Run(add)) return false;
            Select(new Selection(SelectionKind.Track, add.TrackId));
            return true;
        }

        public bool RenameSelectedTrack(string name) => Selection.Kind == SelectionKind.Track && Run(new RenameTrack(Selection.Id, name));

        // Plays a clip on the selected placed object, stored as its "animation" data so it saves and undoes.
        public void SetSelectedAnimation(string clip)
        {
            if (Selection.Kind == SelectionKind.PlacedObject) Run(new SetData(Selection.Id, LayoutView.AnimationKey, clip));
        }

        public void DeleteSelection()
        {
            var s = Selection;
            LayoutCommand c = s.Kind switch
            {
                SelectionKind.Wall => new RemoveWall(s.Id),
                SelectionKind.Road => new RemoveRoad(s.Id),
                SelectionKind.Opening => new RemoveOpening(s.Id),
                SelectionKind.Node => new RemoveNode(s.Id),
                SelectionKind.PlacedObject => new RemoveObject(s.Id),
                SelectionKind.Room => new RemoveRoom(s.Id),
                SelectionKind.Track => new RemoveTrack(s.Id),
                _ => null,
            };
            if (c == null) return;
            void Remove() { if (Run(c) && Selection.Equals(s)) Select(Selection.None); }
            if (s.Kind == SelectionKind.Room && ConfirmRemoveRoom != null && ConfirmRemoveRoom(s.Id, Remove)) return;
            Remove();
        }

        // ---------- frame loop ----------

        void Update()
        {
            input.KeyboardTaken = typing || IsKeyboardTaken();
            if (input.Pressed("ToggleBuildMode")) { if (Active) Exit(); else Enter(); }
            if (!Active)
            {
                if (input.Pressed("ToggleDoor") && walker) ToggleNearestDoor(walker.position);
                return;
            }

            Vector2 screen = input.Vector("Point");
            bool overUI = IsPointerOverUI(screen);
            if (buildCamera) buildCamera.Tick(input, !overUI, Selection.IsNone, Time.deltaTime);
            Keys();
            Pointer(screen, overUI);
            Measure();
            UpdateGrid();
            UpdateOutline();
        }

        void Changed() => StateChanged?.Invoke();

        void Say(string m) { Message = m; Changed(); }

        bool Run(LayoutCommand c)
        {
            previewKey = null;
            try { History.Execute(c); Message = ""; return true; }
            catch (LayoutException e) { Say(e.Message); return false; }
        }

        string previewKey;

        // Skips the rebuild when the same preview is already showing.
        bool Preview(LayoutCommand c, string key)
        {
            if (History.IsPreviewing && key == previewKey) return true;
            try { History.Preview(c); previewKey = key; return true; }
            catch (LayoutException) { return false; }
        }

        void ClearPreview()
        {
            previewKey = null;
            if (History.IsPreviewing) History.CancelPreview();
        }

        // ---------- keyboard ----------

        void Keys()
        {
            bool fine = input.Held("Fine"), command = input.Held("Command");
            for (int i = 1; i <= 5; i++) if (input.Pressed($"Tool{i}")) SetTool((BuildTool)(i - 1));
            if (input.Pressed("Undo")) { if (fine) Redo(); else Undo(); return; }
            if (input.Pressed("Cancel"))
            {
                if (PendingRoom != null || pendingRoute.Count > 0) { PendingRoom = null; pendingRoute.Clear(); OnRebuilt(); Changed(); }
                else if (drawStart != null || History.IsPreviewing) { drawStart = null; ClearPreview(); }
                else Select(Selection.None);
            }
            if (input.Pressed("Delete")) DeleteSelection();

            int turn = command ? 0 : (input.Pressed("RotateRight") ? 1 : 0) - (input.Pressed("RotateLeft") ? 1 : 0);
            if (turn != 0 && Selection.Kind != SelectionKind.PlacedObject && Tool == BuildTool.Object) placeRotation += turn * (fine ? 15 : 45);

            if (Selection.IsNone) return;
            Vector2 arrow = Arrow();
            int grow = (input.Pressed("Grow") ? 1 : 0) - (input.Pressed("Shrink") ? 1 : 0);
            int wider = (input.Pressed("Wider") ? 1 : 0) - (input.Pressed("Narrower") ? 1 : 0);
            float step = fine ? fineStep : grid;

            switch (Selection.Kind)
            {
                case SelectionKind.Node:
                    if (arrow != Vector2.zero) Run(new MoveNode(Selection.Id, Layout.GetNode(Selection.Id).Position + arrow * step));
                    break;
                case SelectionKind.Wall:
                {
                    var w = Layout.GetWall(Selection.Id);
                    if (arrow != Vector2.zero) Run(new MoveWall(w.Id, arrow * step));
                    if (grow != 0) Run(new SetWall(w.Id, w.Thickness, w.Height + grow * fineStep, w.StyleId));
                    if (wider != 0) Run(new SetWall(w.Id, Mathf.Max(0.05f, w.Thickness + wider * 0.05f), w.Height, w.StyleId));
                    break;
                }
                case SelectionKind.Opening:
                {
                    var o = Layout.GetOpening(Selection.Id, out var w);
                    var s = o.Shape;
                    if (input.Pressed("ToggleDoor") && o.Kind == OpeningKind.Door) view.ToggleDoor(o.Id);
                    if (input.Pressed("FlipHinge") && o.Kind == OpeningKind.Door) { s.HingeAtEnd = !s.HingeAtEnd; Run(new SetOpening(o.Id, s)); return; }
                    if (input.Pressed("FlipSwing") && o.Kind == OpeningKind.Door) { s.SwingFlipped = !s.SwingFlipped; Run(new SetOpening(o.Id, s)); return; }
                    bool left = input.Pressed("NudgeLeft"), right = input.Pressed("NudgeRight");
                    if (left || right)
                    {
                        Vector3 wallDir = view.transform.TransformDirection(new Vector3(w.Direction.x, 0, w.Direction.y));
                        float sign = Vector3.Dot(wallDir, Cam.transform.right) >= 0 ? 1 : -1;
                        s.Offset += (right ? 1 : -1) * sign * fineStep * (fine ? 1 : 5);
                    }
                    if (input.Pressed("NudgeUp") || input.Pressed("NudgeDown"))
                    {
                        float d = (input.Pressed("NudgeUp") ? 1 : -1) * fineStep;
                        if (o.Kind == OpeningKind.Window) s.Sill += d; else s.Height += d;
                    }
                    s.Height += grow * fineStep;
                    if (wider != 0) { s.Width += wider * fineStep * 2; s.Offset -= wider * fineStep; }
                    if (!s.Equals(o.Shape)) Run(new SetOpening(o.Id, s));
                    break;
                }
                case SelectionKind.PlacedObject:
                {
                    var o = Layout.GetObject(Selection.Id);
                    if (command && input.Pressed("Duplicate"))
                    {
                        var c = new PlaceObject(o.PlaceableId, o.Position + CameraAxis(Vector3.right) * grid, o.Rotation, o.Scale, o.Elevation);
                        if (Run(c)) Select(new Selection(SelectionKind.PlacedObject, c.ObjectId));
                        return;
                    }
                    int lift = (input.Pressed("Raise") ? 1 : 0) - (input.Pressed("Lower") ? 1 : 0);
                    if (arrow == Vector2.zero && turn == 0 && grow == 0 && lift == 0) break;
                    Vector2 pos = o.Position + arrow * (fine ? 0.05f : objectGrid);
                    float rot = Mathf.Repeat(o.Rotation + turn * (fine ? 15 : 45), 360);
                    Vector3 scale = o.Scale * (grow > 0 ? 1.1f : grow < 0 ? 1 / 1.1f : 1);
                    float elevation = o.Elevation + lift * (fine ? 0.01f : 0.05f);
                    Run(new SetObjectTransform(o.Id, pos, rot, scale, elevation));
                    break;
                }
            }
        }

        Vector2 Arrow()
        {
            if (input.Pressed("NudgeUp")) return CameraAxis(Vector3.forward);
            if (input.Pressed("NudgeDown")) return CameraAxis(Vector3.back);
            if (input.Pressed("NudgeRight")) return CameraAxis(Vector3.right);
            if (input.Pressed("NudgeLeft")) return CameraAxis(Vector3.left);
            return Vector2.zero;
        }

        // A camera-relative direction snapped to the nearer layout axis.
        Vector2 CameraAxis(Vector3 local)
        {
            Vector3 flat = Cam.transform.TransformDirection(local);
            flat.y = 0;
            Vector3 v = view.transform.InverseTransformDirection(flat);
            return Mathf.Abs(v.x) > Mathf.Abs(v.z) ? new Vector2(Mathf.Sign(v.x), 0) : new Vector2(0, Mathf.Sign(v.z));
        }

        // ---------- pointer ----------

        struct WallHit { public Wall wall; public float along, height, distance; public Vector2 floor; }

        void Pointer(Vector2 screen, bool overUI)
        {
            var ray = Cam.ScreenPointToRay(screen);
            Vector3 ro = view.transform.InverseTransformPoint(ray.origin), rd = view.transform.InverseTransformDirection(ray.direction).normalized;
            Vector2 ground = rd.y < -1e-5f ? XZ(ro + rd * (-ro.y / rd.y)) : XZ(ro);
            bool down = input.Pressed("Click") && !input.Held("Alt") && !overUI;
            bool held = input.Held("Click");
            bool up = input.Released("Click");
            bool fine = input.Held("Fine");

            switch (Tool)
            {
                case BuildTool.Select: SelectTool(screen, ray, ro, rd, ground, down, held, up, fine); break;
                case BuildTool.Wall or BuildTool.Road: DrawTool(ground, down, fine, overUI); break;
                case BuildTool.Object: ObjectTool(ro, rd, ground, down, fine, overUI); break;
                case BuildTool.Room: RoomTool(ground, down, overUI); break;
                case BuildTool.Track: TrackTool(ground, down, overUI); break;
                default: OpeningTool(ro, rd, down, overUI); break;
            }
        }

        // Walls are hit-tested against their centre plane rather than colliders, so previewed holes don't flicker.
        WallHit? HitWall(Vector3 ro, Vector3 rd, Wall only = null)
        {
            WallHit? best = null;
            foreach (var w in only != null ? new[] { only } : Layout.Walls.ToArray())
            {
                Vector3 a = new(w.Start.Position.x, 0, w.Start.Position.y), d = new(w.Direction.x, 0, w.Direction.y);
                Vector3 n = new(-d.z, 0, d.x);
                float denom = Vector3.Dot(n, rd);
                if (Mathf.Abs(denom) < 1e-6f) continue;
                float t = Vector3.Dot(n, a - ro) / denom;
                if (t < 0 || (best != null && t >= best.Value.distance)) continue;
                Vector3 p = ro + rd * t;
                float along = Vector3.Dot(p - a, d);
                if (only == null && (along < 0 || along > w.Length || p.y < 0 || p.y > w.Height)) continue;
                best = new WallHit { wall = w, along = along, height = p.y, distance = t, floor = XZ(p - rd * 0.01f) };
            }
            return best;
        }

        void SelectTool(Vector2 screen, Ray ray, Vector3 ro, Vector3 rd, Vector2 ground, bool down, bool held, bool up, bool fine)
        {
            if (down)
            {
                pressScreen = screen; dragMoved = false; dragOrigin = ground; dragCommand = null;
                var picked = Pick(ray, ro, rd, out var wallHit, out dragRoad);
                Select(picked);
                drag = picked.Kind switch
                {
                    SelectionKind.Node => dragRoad != null ? Drag.Handle : Drag.Node,
                    SelectionKind.Wall => Drag.Wall,
                    SelectionKind.Opening => Drag.Opening,
                    SelectionKind.PlacedObject => Drag.Object,
                    _ => Drag.None,
                };
                if (drag == Drag.Object) dragOffset = Layout.GetObject(picked.Id).Position - ground;
                if (drag == Drag.Opening && wallHit != null) dragOffset = new Vector2(wallHit.Value.along - Layout.GetOpening(picked.Id, out _).Shape.Offset, 0);
                return;
            }
            if (held && drag != Drag.None)
            {
                if (!dragMoved && Vector2.Distance(screen, pressScreen) < 4) return;
                dragMoved = true;
                var c = DragCommand(ro, rd, ground, fine, final: false);
                if (c != null && Preview(c, Key(c))) dragCommand = c;
            }
            if (up && drag != Drag.None)
            {
                if (dragMoved && dragCommand != null)
                {
                    var final = DragCommand(ro, rd, ground, fine, final: true) ?? dragCommand;
                    if (!Run(final)) ClearPreview();
                    else if (final is MoveNode m) Select(new Selection(SelectionKind.Node, m.ResultNodeId));
                }
                else ClearPreview();
                drag = Drag.None;
            }
        }

        LayoutCommand DragCommand(Vector3 ro, Vector3 rd, Vector2 ground, bool fine, bool final)
        {
            // Previews always apply to the committed layout, so every command here is absolute from the drag start.
            switch (drag)
            {
                case Drag.Node:
                {
                    var n = Layout.GetNode(Selection.Id);
                    var target = SnapPoint(ground, null, fine, n, Layout.RoadsAt(n).Any());
                    return new MoveNode(n.Id, target, connect: final);
                }
                case Drag.Handle:
                {
                    var n = History.Committed.GetNode(Selection.Id);
                    return new SetRoadHandle(dragRoad, n.Id, ground - n.Position, n.HandlesBroken || input.Held("Command"));
                }
                case Drag.Wall:
                    return new MoveWall(Selection.Id, Snap(ground) - Snap(dragOrigin));
                case Drag.Opening:
                {
                    var o = Layout.GetOpening(Selection.Id, out var w);
                    var hit = HitWall(ro, rd, w);
                    if (hit == null) return null;
                    var s = o.Shape;
                    s.Offset = Mathf.Clamp(Mathf.Round((hit.Value.along - dragOffset.x) / fineStep) * fineStep, 0, Mathf.Max(0, w.Length - s.Width));
                    return new SetOpening(o.Id, s);
                }
                case Drag.Object:
                {
                    var o = Layout.GetObject(Selection.Id);
                    var p = view.Catalog ? view.Catalog.Find(o.PlaceableId) : null;
                    if (p == null) return null;
                    var (pos, rot) = Placement.Place(Layout, p, ground + dragOffset, o.Rotation, o.Scale, objectGrid, fine);
                    return new SetObjectTransform(o.Id, pos, rot, o.Scale, o.Elevation);
                }
            }
            return null;
        }

        static string Key(LayoutCommand c) => c switch
        {
            MoveNode m => $"node {m.NodeId} {m.To}",
            SetRoadHandle m => $"handle {m.RoadId} {m.NodeId} {m.Handle} {m.Broken}",
            MoveWall m => $"wall {m.WallId} {m.Delta}",
            SetOpening m => $"opening {m.OpeningId} {m.Shape.Offset}",
            SetObjectTransform m => $"object {m.ObjectId} {m.Position} {m.Rotation}",
            _ => null,
        };

        // `road` is set when a road's handle at the picked node was hit.
        Selection Pick(Ray ray, Vector3 ro, Vector3 rd, out WallHit? wallHit, out string road)
        {
            road = null;
            wallHit = HitWall(ro, rd);
            float wallWorld = wallHit != null ? Vector3.Distance(ray.origin, view.transform.TransformPoint(ro + rd * wallHit.Value.distance)) : float.MaxValue;
            foreach (var h in Physics.RaycastAll(ray, 1000).OrderBy(h => h.distance))
            {
                if (h.distance > wallWorld + 0.01f) break;
                var handle = h.collider.GetComponent<NodeHandle>();
                if (handle) { road = handle.RoadId; return new Selection(SelectionKind.Node, handle.Id); }
                var el = h.collider.GetComponentInParent<LayoutElement>();
                if (el && el.Kind == LayoutElementKind.PlacedObject && el.transform.IsChildOf(view.transform)) return new Selection(SelectionKind.PlacedObject, el.Id);
                if (el && el.Kind == LayoutElementKind.Road && el.transform.IsChildOf(view.transform)) return new Selection(SelectionKind.Road, el.Id);
                if (el && el.Kind == LayoutElementKind.Junction && el.transform.IsChildOf(view.transform)) return new Selection(SelectionKind.Node, el.Id);
            }
            if (wallHit == null) return Selection.None;
            var hit = wallHit.Value;
            var opening = hit.wall.Openings.FirstOrDefault(o => hit.along >= o.Shape.Offset && hit.along <= o.Shape.Offset + o.Shape.Width && hit.height >= o.Bottom && hit.height <= o.Bottom + o.Shape.Height);
            return opening != null ? new Selection(SelectionKind.Opening, opening.Id) : new Selection(SelectionKind.Wall, hit.wall.Id);
        }

        // The Wall and Road tools: click to start, then click each corner. Roads snap to the grid at any angle and curve
        // through each point; Shift (`free`) lays a straight one.
        void DrawTool(Vector2 ground, bool down, bool free, bool overUI)
        {
            if (input.Pressed("Orbit") && drawStart != null) { drawStart = null; ClearPreview(); return; }
            if (overUI) { ClearPreview(); return; }
            bool road = Tool == BuildTool.Road;
            Vector2 p = road ? SnapPoint(ground, null, false, null, true) : SnapPoint(ground, drawStart, free, null);
            drawEnd = p;
            var style = view.DefaultStyle;
            float thickness = style ? style.thickness : 0.2f, height = style ? style.height : 2.7f;
            float width = view.DefaultRoadStyle ? view.DefaultRoadStyle.width : 6;

            if (drawStart == null)
            {
                ClearPreview();
                if (down) drawStart = p;
                return;
            }
            LayoutCommand add = road ? new AddRoad(drawStart.Value, p, width, smooth: !free) : new AddWall(drawStart.Value, p, thickness, height);
            if (!down) { if (!Preview(add, $"add {Tool} {drawStart} {p} {free}")) ClearPreview(); return; }
            if (Vector2.Distance(drawStart.Value, p) < (road ? Layout.MinRoadLength : Layout.MinWallLength)) return;
            previewKey = null;
            if (!Run(add)) return;
            var end = Layout.FindNode(p, Layout.Epsilon);
            bool joins = end != null && (road ? Layout.RoadsAt(end).Count() : Layout.WallsAt(end).Count()) > 1;
            drawStart = joins ? null : p;
            if (joins) Say(road ? joinedRoadMessage : joinedWallMessage);
        }

        // Snap order: an existing node of the same kind (wall or road), then the grid (axis-locked to `start`), then
        // onto a wall's centreline, or for roads onto the curve of the road under the point.
        Vector2 SnapPoint(Vector2 raw, Vector2? start, bool free, Node exclude, bool road = false)
        {
            var node = Layout.Nodes.Where(n => n != exclude && Layout.RoadsAt(n).Any() == road && Vector2.Distance(n.Position, raw) <= nodeSnapRadius)
                .OrderBy(n => Vector2.Distance(n.Position, raw)).FirstOrDefault();
            if (node != null) return node.Position;
            Vector2 p = free ? raw : Snap(raw);
            if (start != null && !free)
            {
                Vector2 d = p - start.Value;
                p = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2(p.x, start.Value.y) : new Vector2(start.Value.x, p.y);
            }
            if (road) return Layout.FindRoadInterior(p, 0, out float t, exclude) is { } r ? r.PointAt(t) : p;
            var wall = Layout.FindWallInterior(p, 0.15f, out float along, exclude);
            return wall != null ? wall.PointAt(along) : p;
        }

        void OpeningTool(Vector3 ro, Vector3 rd, bool down, bool overUI)
        {
            if (overUI) { ClearPreview(); return; }
            var hit = HitWall(ro, rd);
            if (hit == null) { ClearPreview(); return; }
            var w = hit.Value.wall;
            bool door = Tool == BuildTool.Door;
            var s = door
                ? new OpeningShape { Width = 0.9f, Height = Mathf.Min(2.1f, w.Height - 0.1f) }
                : new OpeningShape { Width = 1.2f, Height = Mathf.Min(1.2f, w.Height - 1.1f), Sill = 0.9f };
            s.Offset = Mathf.Clamp(Mathf.Round((hit.Value.along - s.Width / 2) / fineStep) * fineStep, 0, Mathf.Max(0, w.Length - s.Width));
            var add = new AddOpening(w.Id, door ? OpeningKind.Door : OpeningKind.Window, s);
            if (!down) { if (!Preview(add, $"opening {w.Id} {add.Kind} {s.Offset}")) ClearPreview(); return; }
            previewKey = null;
            if (Run(add)) Select(new Selection(SelectionKind.Opening, add.OpeningId));
        }

        void ObjectTool(Vector3 ro, Vector3 rd, Vector2 ground, bool down, bool free, bool overUI)
        {
            if (overUI || ActivePlaceable == null) { ClearPreview(); return; }
            var hit = HitWall(ro, rd);
            var raw = hit != null ? hit.Value.floor : ground;
            var (pos, rot) = Placement.Place(Layout, ActivePlaceable, raw, placeRotation, Vector3.one, objectGrid, free);
            var place = new PlaceObject(ActivePlaceable.id, pos, rot);
            if (!down) { if (!Preview(place, $"place {place.PlaceableId} {pos} {rot}")) ClearPreview(); return; }
            previewKey = null;
            if (Run(place)) Select(new Selection(SelectionKind.PlacedObject, place.ObjectId));
        }

        IReadOnlyList<Space> Spaces => spaces ??= Layout.EnclosedSpaces();

        // Click a room's point or space to select it, or an enclosed space without one to name it.
        void RoomTool(Vector2 ground, bool down, bool overUI)
        {
            hoveredSpace = overUI ? null : Spaces.SpaceAt(ground);
            if (!down) return;
            var near = Layout.Rooms.Where(r => Vector2.Distance(r.Position, ground) < 0.75f).OrderBy(r => Vector2.Distance(r.Position, ground)).FirstOrDefault()
                ?? (hoveredSpace != null ? Layout.Rooms.FirstOrDefault(r => hoveredSpace.Contains(r.Position)) : null);
            if (near != null) { Select(new Selection(SelectionKind.Room, near.Id)); return; }
            Select(Selection.None);
            if (Layout.CheckRoomPosition(ground) is { } reason) { Say(reason); return; }
            PendingRoom = ground;
            Say("");
        }

        // Click roads in driving order to pick a new track's route, and the last one again to drop it; once they close a
        // loop the panel names it. Click a track's label to select it, then its roads to move its start line.
        internal void TrackTool(Vector2 ground, bool down, bool overUI)
        {
            if (!down || overUI) return;
            var road = Layout.FindRoadInterior(ground, 0, out _);
            if (pendingRoute.Count == 0)
            {
                if (Selection.Kind == SelectionKind.Track && road != null && Layout.GetTrack(Selection.Id).Route.Contains(road.Id))
                {
                    Run(new MoveStartLine(Selection.Id, ground));
                    return;
                }
                var near = Layout.Tracks.Where(t => Vector2.Distance(TrackPoint(t), ground) < 1.5f).OrderBy(t => Vector2.Distance(TrackPoint(t), ground)).FirstOrDefault();
                if (near != null) { Select(new Selection(SelectionKind.Track, near.Id)); return; }
                Select(Selection.None);
            }
            if (road == null) return;
            if (pendingRoute.Count > 0 && pendingRoute[^1] == road.Id) pendingRoute.RemoveAt(pendingRoute.Count - 1);
            else if (!pendingRoute.Contains(road.Id)) pendingRoute.Add(road.Id);
            OnRebuilt();
            Say("");
        }

        // Where a track's label stands: its start line, or while it's open, the middle of the roads left in its route.
        Vector2 TrackPoint(Track t)
        {
            if (Layout.PointAlong(t, 0) is { } start) return start.point;
            var left = t.Route.Select(id => Layout.Roads.FirstOrDefault(r => r.Id == id)).Where(r => r != null).Select(r => r.PointAt(0.5f)).ToList();
            return left.Count > 0 ? left.Aggregate((a, b) => a + b) / left.Count : Vector2.zero;
        }

        void EndDrag()
        {
            drag = Drag.None;
            dragCommand = null;
        }

        // ---------- doors in Walk mode ----------

        public bool ToggleNearestDoor(Vector3 worldPosition)
        {
            Vector2 p = XZ(view.transform.InverseTransformPoint(worldPosition));
            var best = Layout.Walls
                .SelectMany(w => w.Openings.Where(o => o.Kind == OpeningKind.Door).Select(o => (o, at: w.PointAt(o.Shape.Offset + o.Shape.Width / 2))))
                .OrderBy(x => Vector2.Distance(x.at, p)).FirstOrDefault();
            if (best.o == null || Vector2.Distance(best.at, p) > doorReach) return false;
            view.ToggleDoor(best.o.Id);
            return true;
        }

        // ---------- grid and measurements ----------

        void Measure()
        {
            LabelRooms();
            trackLabels.Clear();
            if (tracks)
                foreach (var t in Layout.Tracks)
                {
                    var p = TrackPoint(t);
                    trackLabels.Add(new TrackLabel(view.transform.TransformPoint(new Vector3(p.x, 1.2f, p.y)), t.Id, t.Name, Layout.Loop(t) == null));
                }
            measurements.Clear();
            if (Tool is BuildTool.Wall or BuildTool.Road && drawStart != null)
            {
                Vector2 d = drawEnd - drawStart.Value;
                if (d.magnitude < Layout.MinWallLength) return;
                float angle = Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 360);
                float top = Tool == BuildTool.Road ? 0 : view.DefaultStyle ? view.DefaultStyle.height : 2.7f;
                AddMeasurement((drawStart.Value + drawEnd) / 2, top + 0.2f, d.magnitude, input.Held("Fine") ? angle : float.NaN);
                return;
            }
            IEnumerable<Wall> walls = Enumerable.Empty<Wall>();
            if (Selection.Kind == SelectionKind.Node && Layout.Nodes.FirstOrDefault(n => n.Id == Selection.Id) is { } node)
                walls = Layout.WallsAt(node);
            else if (Selection.Kind == SelectionKind.Wall && Layout.Walls.FirstOrDefault(w => w.Id == Selection.Id) is { } wall)
                walls = Layout.WallsAt(wall.Start).Concat(Layout.WallsAt(wall.End)).Distinct();
            foreach (var w in walls) AddMeasurement((w.Start.Position + w.End.Position) / 2, w.Height + 0.2f, w.Length);
            IEnumerable<Road> roadsShown = Enumerable.Empty<Road>();
            if (Selection.Kind == SelectionKind.Node && Layout.Nodes.FirstOrDefault(n => n.Id == Selection.Id) is { } roadNode)
                roadsShown = Layout.RoadsAt(roadNode);
            else if (Selection.Kind == SelectionKind.Road && Layout.Roads.FirstOrDefault(r => r.Id == Selection.Id) is { } road)
                roadsShown = new[] { road };
            foreach (var r in roadsShown) AddMeasurement(r.PointAt(0.5f), 0.2f, r.Length);
        }

        void LabelRooms()
        {
            roomLabels.Clear();
            if (!rooms) return;
            foreach (var r in Layout.Rooms)
                roomLabels.Add(new RoomLabel(view.transform.TransformPoint(new Vector3(r.Position.x, 1.2f, r.Position.y)), r.Id, r.Name, Spaces.SpaceAt(r.Position) == null));
        }

        // The hovered space, and the selected or pending room's space, as bands on the floor just inside the walls.
        // Every outline and hole edge has its space on its left.
        void UpdateOutline()
        {
            if (!outlineRenderer)
            {
                var go = new GameObject("Room Outline");
                go.transform.SetParent(view.transform, false);
                outlineMesh = new Mesh { name = "Room Outline" };
                go.AddComponent<MeshFilter>().sharedMesh = outlineMesh;
                outlineRenderer = go.AddComponent<MeshRenderer>();
                outlineRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                outlineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            void Band(Space s, Color c, float width)
            {
                if (s == null) return;
                foreach (var ring in s.Holes.Prepend(s.Outline))
                    for (int i = 0; i < ring.Count; i++)
                    {
                        Vector2 p = ring[i], q = ring[(i + 1) % ring.Count], n = Vector2.Perpendicular((q - p).normalized);
                        var w = Layout.Walls.FirstOrDefault(x => (x.Start.Position == p && x.End.Position == q) || (x.Start.Position == q && x.End.Position == p));
                        float inset = (w != null ? w.Thickness / 2 : 0.1f) + 0.02f;
                        int b = verts.Count;
                        foreach (var v in new[] { p + n * inset, p + n * (inset + width), q + n * (inset + width), q + n * inset }) { verts.Add(new Vector3(v.x, 0.03f, v.y)); colors.Add(c); }
                        tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3, b, b + 2, b + 1, b, b + 3, b + 2 });
                    }
            }
            if (Tool == BuildTool.Room) Band(hoveredSpace, new Color(roomColor.r, roomColor.g, roomColor.b, 0.6f), 0.15f);
            var chosen = Selection.Kind == SelectionKind.Room && Layout.Rooms.FirstOrDefault(r => r.Id == Selection.Id) is { } room ? Spaces.SpaceAt(room.Position)
                : PendingRoom is { } at ? Spaces.SpaceAt(at) : null;
            Band(chosen, roomColor, 0.3f);
            outlineMesh.Clear();
            outlineMesh.SetVertices(verts);
            outlineMesh.SetColors(colors);
            outlineMesh.SetTriangles(tris, 0);
            outlineRenderer.enabled = verts.Count > 0;
        }

        void AddMeasurement(Vector2 at, float height, float length, float angle = float.NaN) =>
            measurements.Add(new Measurement(view.transform.TransformPoint(new Vector3(at.x, height, at.y)), length, angle));

        // A fading line grid on the layout's floor, centred on what the camera looks at.
        void UpdateGrid()
        {
            if (!gridRenderer)
            {
                var go = new GameObject("Build Grid");
                go.transform.SetParent(view.transform, false);
                gridMesh = new Mesh { name = "Build Grid" };
                go.AddComponent<MeshFilter>().sharedMesh = gridMesh;
                gridRenderer = go.AddComponent<MeshRenderer>();
                gridRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                gridRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            gridRenderer.enabled = showGrid;
            if (!showGrid) return;

            var t = Cam.transform;
            Vector3 ro = view.transform.InverseTransformPoint(t.position), rd = view.transform.InverseTransformDirection(t.forward);
            Vector2 focus = rd.y < -0.05f ? XZ(ro + rd * (-ro.y / rd.y)) : XZ(ro);
            Vector2 center = new(Mathf.Round(focus.x), Mathf.Round(focus.y));
            if (center == gridCenter && gridStep == grid && gridBuiltRadius == gridRadius && gridBuiltColor == gridColor) return;
            gridCenter = center; gridStep = grid; gridBuiltRadius = gridRadius; gridBuiltColor = gridColor;
            float radius = Mathf.Max(grid, gridRadius);

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            int n = Mathf.CeilToInt(radius / grid);
            for (int i = -n; i <= n; i++)
            {
                float o = i * grid;
                float alpha = gridColor.a * (Mathf.Abs(o - Mathf.Round(o)) < 1e-4f ? 1 : 0.45f);
                for (int j = -n; j < n; j++)
                {
                    float a = j * grid, b = a + grid;
                    Line(new Vector2(o, a), new Vector2(o, b));
                    Line(new Vector2(a, o), new Vector2(b, o));
                }
                void Line(Vector2 p, Vector2 q)
                {
                    foreach (var v in new[] { p, q })
                    {
                        verts.Add(new Vector3(center.x + v.x, 0.01f, center.y + v.y));
                        float f = Mathf.Clamp01(1 - v.sqrMagnitude / (radius * radius));
                        colors.Add(new Color(gridColor.r, gridColor.g, gridColor.b, alpha * f));
                    }
                }
            }
            gridMesh.Clear();
            gridMesh.indexFormat = verts.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            gridMesh.SetVertices(verts);
            gridMesh.SetColors(colors);
            gridMesh.SetIndices(Enumerable.Range(0, verts.Count).ToArray(), MeshTopology.Lines, 0);
        }

        // ---------- handles and highlight ----------

        void OnRebuilt()
        {
            if (!view) return;
            spaces = null;
            hoveredSpace = null;
            if (!SelectionExists()) { Selection = Selection.None; Changed(); }
            foreach (var r in tinted) if (r) r.SetPropertyBlock(null);
            tinted.Clear();
            if (handles) Destroy(handles.gameObject);
            if (Active)
            {
                handles = new GameObject("Node Handles").transform;
                handles.SetParent(view.transform, false);
                float top = Layout.Walls.Select(w => w.Height).DefaultIfEmpty(0).Max() + 0.25f;
                var gaps = Tool == BuildTool.Room ? Layout.OpenEnds().Select(n => n.Id).ToHashSet() : new HashSet<string>();
                foreach (var n in Layout.Nodes)
                {
                    var t = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                    t.name = n.Id;
                    t.SetParent(handles, false);
                    t.localPosition = new Vector3(n.Position.x, Layout.RoadsAt(n).Any() ? 0.25f : top, n.Position.y);
                    bool sel = Selection.Kind == SelectionKind.Node && Selection.Id == n.Id;
                    bool gap = gaps.Contains(n.Id);
                    t.localScale = Vector3.one * (sel || gap ? 0.45f : 0.32f);
                    t.gameObject.AddComponent<NodeHandle>().Id = n.Id;
                    Tint(t.GetComponent<Renderer>(), sel ? highlight : gap ? gapColor : handleColor);
                }
                if (Selection.Kind == SelectionKind.Node && Layout.Nodes.FirstOrDefault(n => n.Id == Selection.Id) is { } at)
                    foreach (var r in Layout.RoadsAt(at))
                    {
                        Vector2 control = r.Start == at ? r.StartControl : r.EndControl, d = control - at.Position;
                        var knob = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                        knob.name = $"{r.Id} handle";
                        knob.SetParent(handles, false);
                        knob.localPosition = new Vector3(control.x, 0.25f, control.y);
                        knob.localScale = Vector3.one * 0.3f;
                        var h = knob.gameObject.AddComponent<NodeHandle>();
                        h.Id = at.Id;
                        h.RoadId = r.Id;
                        Tint(knob.GetComponent<Renderer>(), highlight);
                        var stem = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                        Destroy(stem.GetComponent<Collider>());
                        stem.SetParent(handles, false);
                        stem.localPosition = new Vector3((at.Position.x + control.x) / 2, 0.25f, (at.Position.y + control.y) / 2);
                        if (d != Vector2.zero) stem.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0, d.y));
                        stem.localScale = new Vector3(0.05f, 0.05f, d.magnitude);
                        Tint(stem.GetComponent<Renderer>(), highlight);
                    }
            }
            // The selected element, and the roads of the selected track or the route being picked.
            var route = Selection.Kind == SelectionKind.Track && Layout.Tracks.FirstOrDefault(t => t.Id == Selection.Id) is { } track ? track.Route : pendingRoute;
            if (Active)
                foreach (var el in view.GetComponentsInChildren<LayoutElement>())
                    if ((el.Id == Selection.Id && Selection.Kind is SelectionKind.Wall or SelectionKind.Opening or SelectionKind.PlacedObject or SelectionKind.Road or SelectionKind.Track)
                        || (el.Kind == LayoutElementKind.Road && route.Contains(el.Id)))
                        foreach (var r in (el.Kind is LayoutElementKind.Wall or LayoutElementKind.Road or LayoutElementKind.Track) ? el.GetComponents<Renderer>() : el.GetComponentsInChildren<Renderer>())
                            Tint(r, highlight);
        }

        bool SelectionExists()
        {
            var s = Selection;
            return s.Kind switch
            {
                SelectionKind.None => true,
                SelectionKind.Node => Layout.Nodes.Any(n => n.Id == s.Id),
                SelectionKind.Wall => Layout.Walls.Any(w => w.Id == s.Id),
                SelectionKind.Road => Layout.Roads.Any(r => r.Id == s.Id),
                SelectionKind.Opening => Layout.Walls.Any(w => w.Openings.Any(o => o.Id == s.Id)),
                SelectionKind.PlacedObject => Layout.Objects.Any(o => o.Id == s.Id),
                SelectionKind.Room => Layout.Rooms.Any(r => r.Id == s.Id),
                SelectionKind.Track => Layout.Tracks.Any(t => t.Id == s.Id),
                _ => false,
            };
        }

        void Tint(Renderer r, Color c)
        {
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
            block.Clear();
            tinted.Add(r);
        }

        Vector2 Snap(Vector2 v) => new(Mathf.Round(v.x / grid) * grid, Mathf.Round(v.y / grid) * grid);
        static Vector2 XZ(Vector3 v) => new(v.x, v.z);
    }

}
