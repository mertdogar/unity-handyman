using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Handyman
{
    // The Build-mode side panel: tools, undo, the current selection and the catalog. Restyle it with your own
    // style sheet (classes start with "hm-"), or leave this component off and drive BuildModeController from your UI.
    [RequireComponent(typeof(UIDocument))]
    public sealed class BuildModePanel : MonoBehaviour
    {
        [SerializeField] BuildModeController controller;
        [Tooltip("Optional. Defaults to the package's HandymanBuildMode style sheet.")]
        [SerializeField] StyleSheet styleSheet;

        static readonly string[] ToolNames = { "Select", "Wall", "Window", "Door", "Object" };

        UIDocument doc;
        VisualElement panel, walk, catalog, measures;
        Button modeButton, undoButton, redoButton, deleteButton, doorButton;
        Button[] tools;
        Label selection, message, help;

        // Start, not OnEnable: the controller and view must have finished their own setup.
        void Start()
        {
            if (!controller) controller = GetComponent<BuildModeController>();
            doc = GetComponent<UIDocument>();
            if (!doc.panelSettings)
            {
                var settings = ScriptableObject.CreateInstance<PanelSettings>();
                settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("HandymanTheme");
                settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                settings.referenceResolution = new Vector2Int(1280, 720);
                settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                settings.match = 0.5f;
                doc.panelSettings = settings;
            }
            Build();
            controller.StateChanged += Refresh;
            controller.View.Rebuilt += Refresh;
            controller.IsPointerOverUI = IsPointerOverUI;
            Refresh();
        }

        void OnDisable()
        {
            if (!controller) return;
            controller.StateChanged -= Refresh;
            if (controller.View) controller.View.Rebuilt -= Refresh;
            controller.IsPointerOverUI = _ => false;
        }

        public bool IsPointerOverUI(Vector2 screen)
        {
            var root = doc ? doc.rootVisualElement : null;
            if (root?.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            return root.panel.Pick(p) != null;
        }

        void Build()
        {
            var root = doc.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.styleSheets.Add(styleSheet ? styleSheet : Resources.Load<StyleSheet>("HandymanBuildMode"));

            walk = new VisualElement();
            walk.AddToClassList("hm-walk");
            walk.Add(new Label("Walk mode · Tab to build · T opens the nearest door"));
            root.Add(walk);

            panel = new VisualElement();
            panel.AddToClassList("hm-panel");
            root.Add(panel);
            panel.Add(Classed(new Label("Handyman"), "hm-title"));
            modeButton = Classed(Classed(new Button(() => controller.Exit()) { text = "Walk around (Tab)" }, "hm-button"), "hm-mode");
            panel.Add(modeButton);

            var toolRow = Classed(new VisualElement(), "hm-row");
            tools = ToolNames.Select((n, i) => Classed(new Button(() => controller.SetTool((BuildTool)i)) { text = n, tooltip = $"Key {i + 1}" }, "hm-button")).ToArray();
            foreach (var b in tools) toolRow.Add(b);
            panel.Add(toolRow);

            var actions = Classed(new VisualElement(), "hm-row");
            undoButton = Classed(new Button(() => controller.Undo()) { text = "Undo" }, "hm-button");
            redoButton = Classed(new Button(() => controller.Redo()) { text = "Redo" }, "hm-button");
            deleteButton = Classed(new Button(() => controller.DeleteSelection()) { text = "Delete" }, "hm-button");
            doorButton = Classed(new Button(() => controller.View.ToggleDoor(controller.Selection.Id)) { text = "Open/Close" }, "hm-button");
            foreach (var b in new[] { undoButton, redoButton, deleteButton, doorButton }) actions.Add(b);
            panel.Add(actions);

            var scroll = Classed(new ScrollView(), "hm-scroll");
            panel.Add(scroll);
            selection = Classed(new Label(), "hm-label");
            message = Classed(Classed(new Label(), "hm-label"), "hm-message");
            catalog = new VisualElement();
            help = Classed(Classed(new Label(), "hm-label"), "hm-help");
            foreach (var e in new VisualElement[] { selection, message, catalog, help }) scroll.Add(e);

            measures = new VisualElement { pickingMode = PickingMode.Ignore };
            measures.StretchToParentSize();
            root.Insert(0, measures);
        }

        void LateUpdate()
        {
            if (measures == null) return;
            var list = controller.Active ? controller.Measurements : System.Array.Empty<Measurement>();
            var cam = controller.ViewCamera;
            while (measures.childCount < list.Count) measures.Add(Classed(new Label { pickingMode = PickingMode.Ignore }, "hm-measure"));
            for (int i = 0; i < measures.childCount; i++)
            {
                var label = (Label)measures[i];
                bool show = i < list.Count && cam && Vector3.Dot(list[i].World - cam.transform.position, cam.transform.forward) > 0;
                label.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(measures.panel, list[i].World, cam);
                label.text = list[i].Text;
                label.style.left = p.x;
                label.style.top = p.y;
            }
        }

        void BuildCatalog()
        {
            catalog.Clear();
            var cat = controller.View.Catalog;
            if (!cat) { catalog.Add(Classed(new Label("Assign a Catalog to the LayoutView to place objects."), "hm-label")); return; }
            foreach (var group in cat.placeables.GroupBy(p => string.IsNullOrEmpty(p.category) ? "Other" : p.category))
            {
                catalog.Add(Classed(new Label(group.Key), "hm-category"));
                var grid = Classed(new VisualElement(), "hm-grid");
                foreach (var p in group)
                {
                    var tile = Classed(new Button(() => controller.SetActivePlaceable(p)), "hm-tile");
                    tile.tooltip = p.againstWall ? "Snaps against walls" : "";
                    if (p.thumbnail) tile.Add(Classed(new Image { image = p.thumbnail }, "hm-thumb"));
                    tile.Add(Classed(new Label(string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName), "hm-tile-label"));
                    tile.EnableInClassList("hm-tile--active", controller.ActivePlaceable == p);
                    grid.Add(tile);
                }
                catalog.Add(grid);
            }
        }

        void Refresh()
        {
            if (panel == null) return;
            bool active = controller.Active;
            panel.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            walk.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            for (int i = 0; i < tools.Length; i++) tools[i].EnableInClassList("hm-button--active", (int)controller.Tool == i);

            var h = controller.View.History;
            undoButton.SetEnabled(h.CanUndo);
            redoButton.SetEnabled(h.CanRedo);
            deleteButton.SetEnabled(!controller.Selection.IsNone);
            bool door = controller.Selection.Kind == SelectionKind.Opening && SelectedOpening()?.Kind == OpeningKind.Door;
            doorButton.SetEnabled(door);

            selection.text = SelectionText();
            message.text = controller.Message;
            message.style.display = string.IsNullOrEmpty(controller.Message) ? DisplayStyle.None : DisplayStyle.Flex;
            catalog.style.display = controller.Tool == BuildTool.Object ? DisplayStyle.Flex : DisplayStyle.None;
            if (controller.Tool == BuildTool.Object) BuildCatalog();
            help.text = HelpText();
        }

        Opening SelectedOpening()
        {
            var l = controller.View.Layout;
            return l.Walls.SelectMany(w => w.Openings).FirstOrDefault(o => o.Id == controller.Selection.Id);
        }

        string SelectionText()
        {
            var s = controller.Selection;
            var l = controller.View.Layout;
            switch (s.Kind)
            {
                case SelectionKind.Wall:
                    var w = l.Walls.FirstOrDefault(x => x.Id == s.Id);
                    return w == null ? "" : $"Wall: {w.Length:0.00} m long, {w.Height:0.0} m high, {w.Thickness:0.00} m thick\nArrows move (Shift 0.1 m) · +/- height · [ ] thickness · Delete";
                case SelectionKind.Node:
                    var n = l.Nodes.FirstOrDefault(x => x.Id == s.Id);
                    return n == null ? "" : $"Node at ({n.Position.x:0.0}, {n.Position.y:0.0}), {Count(l.WallsAt(n).Count(), "wall")}\nDrag onto another node or wall to connect · Arrows move · Delete removes its walls";
                case SelectionKind.Opening:
                    var o = SelectedOpening();
                    if (o == null) return "";
                    var shape = o.Shape;
                    return o.Kind == OpeningKind.Door
                        ? $"Door: {controller.View.GetDoorState(o.Id)}, {shape.Width:0.0} × {shape.Height:0.0} m\n←/→ slide · ↑/↓ height · [ ] width · T open/close · H hinge side · J swing · Delete"
                        : $"Window: {shape.Width:0.0} × {shape.Height:0.0} m, sill {shape.Sill:0.0} m\n←/→ slide · ↑/↓ sill · +/- height · [ ] width · Delete";
                case SelectionKind.PlacedObject:
                    var po = l.Objects.FirstOrDefault(x => x.Id == s.Id);
                    var item = po != null && controller.View.Catalog ? controller.View.Catalog.Find(po.PlaceableId) : null;
                    return po == null ? "" : $"{(item != null && !string.IsNullOrEmpty(item.displayName) ? item.displayName : po.PlaceableId)}, {po.Rotation:0}°, {ScaleText(po.Scale)}, {po.Elevation:0.00} m up\nDrag or arrows move · PgUp/PgDn raise/lower · Z/X rotate · +/- scale · Cmd/Ctrl+D duplicate · Delete";
                default:
                    var c = controller.View.History.Committed;
                    return $"{Count(c.Walls.Count, "wall")} · {Count(c.Walls.Sum(x => x.Openings.Count), "opening")} · {Count(c.Objects.Count, "object")}\nNothing selected: arrows pan the camera";
            }
        }

        static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";

        static string ScaleText(Vector3 s) =>
            Mathf.Approximately(s.x, s.y) && Mathf.Approximately(s.y, s.z) ? $"scale {s.x:0.00}" : $"scale {s.x:0.00} × {s.y:0.00} × {s.z:0.00}";

        string HelpText() => controller.Tool switch
        {
            BuildTool.Select => "Select: click a wall, opening, object or blue node. Drag to move; drop a node on another node or a wall to connect.",
            BuildTool.Wall => "Wall: click to start, click each corner. Snaps to the grid, straight along it; hold Shift for any angle. Ending on a wall connects and ends the chain. Esc or right-click stops.",
            BuildTool.Window => "Window: hover a wall and click to cut a window.",
            BuildTool.Door => "Door: hover a wall and click to place a door.",
            _ => "Object: pick from the catalog, click to place. Z/X turn the next one. Wall-hugging items snap flush to walls; Shift places freely.",
        } + "\nCamera: right-drag or Alt+drag orbit · scroll zoom · Shift+scroll, WASD or middle-drag pan · Q/E rotate · R/F zoom · Cmd/Ctrl+Z undo (+Shift redo)";

        static T Classed<T>(T e, string cls) where T : VisualElement
        {
            e.AddToClassList(cls);
            return e;
        }
    }
}
