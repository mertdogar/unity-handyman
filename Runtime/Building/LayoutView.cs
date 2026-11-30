using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Handyman
{
    public enum DoorState { Closed, Opening, Open, Closing }

    // Shows a layout in the scene and keeps it in sync: every change to the history rebuilds the walls,
    // openings and placed objects under this transform. Layout coordinates are this transform's local XZ plane.
    [DisallowMultipleComponent]
    public sealed class LayoutView : MonoBehaviour
    {
        public const float DoorSeconds = 0.25f;

        [SerializeField] WallStyle defaultStyle;
        [SerializeField] List<WallStyle> styles = new();
        [SerializeField] Catalog catalog;

        LayoutHistory history;
        Transform built;
        readonly List<Mesh> meshes = new();
        readonly Dictionary<string, Door> doors = new();
        static Material fallback;

        sealed class Door
        {
            public DoorState state;
            public float t;
            public float openAngle;
            public Transform pivot;
            public Collider blocker;
        }

        public event Action Rebuilt;
        public event Action<string, DoorState> DoorStateChanged;

        public WallStyle DefaultStyle { get => defaultStyle; set { defaultStyle = value; Rebuild(); } }
        public List<WallStyle> Styles => styles;
        public Catalog Catalog { get => catalog; set { catalog = value; Rebuild(); } }

        public LayoutHistory History
        {
            get { if (history == null) Use(new LayoutHistory()); return history; }
        }

        public Layout Layout => History.Layout;

        public void Use(LayoutHistory h)
        {
            if (history != null) history.Changed -= Rebuild;
            history = h ?? throw new ArgumentNullException(nameof(h));
            history.Changed += Rebuild;
            Rebuild();
        }

        public string Save(bool pretty = true) => LayoutJson.ToJson(Layout, pretty);

        // Replaces the layout and starts a fresh undo history from it. Door states reset to closed.
        public void Load(string json)
        {
            var layout = LayoutJson.FromJson(json);
            doors.Clear();
            Use(new LayoutHistory(layout));
        }

        public WallStyle StyleFor(Wall w)
        {
            if (string.IsNullOrEmpty(w.StyleId) || (defaultStyle && defaultStyle.id == w.StyleId)) return defaultStyle;
            return styles.FirstOrDefault(s => s && s.id == w.StyleId) ?? throw new LayoutException($"Wall \"{w.Id}\" uses unknown style \"{w.StyleId}\"");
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
            if (history != null) history.Changed -= Rebuild;
            DestroyMeshes();
        }

        public void Rebuild()
        {
            if (history == null) return;
            if (built) { built.gameObject.SetActive(false); Kill(built.gameObject); }
            DestroyMeshes();
            built = new GameObject("Built").transform;
            built.SetParent(transform, false);

            var layout = history.Layout;
            var previous = new Dictionary<string, Door>(doors);
            doors.Clear();
            foreach (var w in layout.Walls) BuildWall(layout, w, previous);
            foreach (var o in layout.Objects) BuildObject(o);
            Rebuilt?.Invoke();
        }

        void BuildWall(Layout layout, Wall w, Dictionary<string, Door> previous)
        {
            var style = StyleFor(w);
            var t = Child(built, w.Id, LayoutElementKind.Wall);
            t.localPosition = new Vector3(w.Start.Position.x, 0, w.Start.Position.y);
            t.localRotation = Quaternion.LookRotation(new Vector3(w.Direction.x, 0, w.Direction.y));

            var mesh = new BoxMesh();
            foreach (var r in LayoutGeometry.SolidPieces(layout, w))
            {
                Vector3 c = new(0, r.center.y, r.center.x), s = new(w.Thickness, r.height, r.width);
                mesh.Add(c, s);
                AddBox(t.gameObject, c, s);
            }
            Render(t.gameObject, mesh, w.Id, Mat(style ? style.wall : null));

            foreach (var o in w.Openings)
            {
                var ot = Child(t, o.Id, LayoutElementKind.Opening);
                float mid = o.Shape.Offset + o.Shape.Width / 2;
                Vector3 hole = new(0, o.Bottom + o.Shape.Height / 2, mid), holeSize = new(w.Thickness, o.Shape.Height, o.Shape.Width);
                if (o.Kind == OpeningKind.Window)
                {
                    var m = new BoxMesh();
                    m.Add(hole, new Vector3(w.Thickness * 0.25f, o.Shape.Height, o.Shape.Width), 0);
                    m.Add(new Vector3(0, o.Shape.Sill + 0.03f, mid), new Vector3(w.Thickness + 0.08f, 0.06f, o.Shape.Width + 0.08f), 1);
                    Render(ot.gameObject, m, o.Id, Mat(style ? style.glass : null), Mat(style ? style.sill : null));
                    AddBox(ot.gameObject, hole, holeSize);
                }
                else BuildDoor(w, o, ot, hole, holeSize, style, previous);
            }
        }

        void BuildDoor(Wall w, Opening o, Transform ot, Vector3 hole, Vector3 holeSize, WallStyle style, Dictionary<string, Door> previous)
        {
            AddBox(ot.gameObject, hole, holeSize).isTrigger = true; // lets raycasts find an open door
            var blocker = AddBox(ot.gameObject, hole, holeSize);

            var pivot = new GameObject("Hinge").transform;
            pivot.SetParent(ot, false);
            pivot.localPosition = new Vector3(0, 0, o.Shape.HingeAtEnd ? o.Shape.Offset + o.Shape.Width : o.Shape.Offset);
            var panel = new GameObject("Panel");
            panel.transform.SetParent(pivot, false);
            var m = new BoxMesh();
            m.Add(new Vector3(0, o.Shape.Height / 2, (o.Shape.HingeAtEnd ? -1 : 1) * o.Shape.Width / 2), new Vector3(0.05f, o.Shape.Height - 0.01f, o.Shape.Width - 0.02f));
            Render(panel, m, o.Id, Mat(style ? style.door : null));

            var d = previous.TryGetValue(o.Id, out var old) ? old : new Door();
            d.pivot = pivot;
            d.blocker = blocker;
            d.openAngle = (o.Shape.HingeAtEnd ? -90 : 90) * (o.Shape.SwingFlipped ? -1 : 1);
            blocker.enabled = d.state != DoorState.Open;
            pivot.localRotation = Quaternion.Euler(0, d.openAngle * d.t, 0);
            doors[o.Id] = d;
        }

        void BuildObject(PlacedObject o)
        {
            var p = (catalog ? catalog.Find(o.PlaceableId) : null) ?? throw new LayoutException($"Placeable \"{o.PlaceableId}\" is not in the catalog");
            if (!p.prefab) throw new LayoutException($"Placeable \"{p.id}\" has no prefab");
            var go = Instantiate(p.prefab, built, false);
            go.name = o.Id;
            go.transform.localPosition = new Vector3(o.Position.x, o.Elevation, o.Position.y);
            go.transform.localRotation = Quaternion.Euler(0, o.Rotation, 0);
            go.transform.localScale = Vector3.Scale(p.prefab.transform.localScale, o.Scale);
            var el = go.AddComponent<LayoutElement>();
            el.Kind = LayoutElementKind.PlacedObject;
            el.Id = o.Id;
            if (!go.GetComponentInChildren<Collider>()) AddBox(go, new Vector3(0, p.size.y / 2, 0), p.size);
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

        void Render(GameObject go, BoxMesh m, string name, params Material[] mats)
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

        void DestroyMeshes()
        {
            foreach (var m in meshes) Kill(m);
            meshes.Clear();
        }

        static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
