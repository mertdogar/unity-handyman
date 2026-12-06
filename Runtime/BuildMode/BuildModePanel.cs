using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Handyman
{
    // The Build-mode side panel: tools, undo, the current selection and the catalog. Restyle it with a style sheet
    // (classes start with "hm-"), reword or translate it through Text, reuse CatalogGrid and MeasurementLabels in
    // your own UI Toolkit UI, or leave this component off and drive BuildModeController from any UI.
    [RequireComponent(typeof(UIDocument))]
    public sealed class BuildModePanel : MonoBehaviour
    {
        [SerializeField] BuildModeController controller;
        [Tooltip("Optional. Added after Handyman's own style sheet, so it only needs the rules you change.")]
        [SerializeField] StyleSheet styleSheet;
        [Tooltip("Leave Handyman's own style sheet out and style everything yourself.")]
        [SerializeField] bool replaceDefaultStyle;
        [SerializeField] BuildModeText text = new();

        // Handyman's own style sheet, for custom UI Toolkit panels that reuse CatalogGrid or MeasurementLabels.
        public static StyleSheet DefaultStyleSheet => Resources.Load<StyleSheet>("HandymanBuildMode");

        // Added after Handyman's own style sheet. Call Rebuild() after changing it.
        public StyleSheet StyleSheet { get => styleSheet; set => styleSheet = value; }

        // Change it, or assign a translated copy, then call Rebuild().
        public BuildModeText Text { get => text; set => text = value ?? new BuildModeText(); }

        UIDocument doc;
        VisualElement panel, walk;
        CatalogGrid catalog;
        MeasurementLabels measures;
        Button undoButton, redoButton, deleteButton, doorButton;
        Button[] tools;
        Label selection, message, help;
        DropdownField animation;
        VisualElement roomRow;
        TextField roomName;
        Button roomButton;
        string roomShown;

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
            Rebuild();
            controller.StateChanged += Refresh;
            controller.View.Rebuilt += Refresh;
            controller.IsPointerOverUI = IsPointerOverUI;
        }

        void OnDisable()
        {
            if (!controller) return;
            controller.StateChanged -= Refresh;
            if (controller.View) controller.View.Rebuilt -= Refresh;
            controller.IsPointerOverUI = _ => false;
            controller.typing = false;
        }

        public bool IsPointerOverUI(Vector2 screen)
        {
            var root = doc ? doc.rootVisualElement : null;
            if (root?.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            return root.panel.Pick(p) != null;
        }

        // Builds the panel again, e.g. after changing Text or the style sheets.
        public void Rebuild()
        {
            if (!doc) return;
            var root = doc.rootVisualElement;
            root.Clear();
            root.styleSheets.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (!replaceDefaultStyle) root.styleSheets.Add(DefaultStyleSheet);
            if (styleSheet) root.styleSheets.Add(styleSheet);

            measures = new MeasurementLabels(controller, text);
            root.Add(measures);

            walk = Classed(new VisualElement(), "hm-walk");
            walk.Add(new Label(text.walkHint));
            root.Add(walk);

            panel = Classed(new VisualElement(), "hm-panel");
            root.Add(panel);
            panel.Add(Classed(new Label(text.title), "hm-title"));
            panel.Add(Classed(Classed(new Button(() => controller.Exit()) { text = text.walkAround }, "hm-button"), "hm-mode"));

            var toolRow = Classed(new VisualElement(), "hm-row");
            tools = Enumerable.Range(0, System.Enum.GetValues(typeof(BuildTool)).Length).Select(i =>
                Classed(new Button(() => controller.SetTool((BuildTool)i)) { text = text.Tool((BuildTool)i), tooltip = i < 5 ? string.Format(text.toolKey, i + 1) : null }, "hm-button")).ToArray();
            foreach (var b in tools) toolRow.Add(b);
            panel.Add(toolRow);

            var actions = Classed(new VisualElement(), "hm-row");
            undoButton = Classed(new Button(() => controller.Undo()) { text = text.undo }, "hm-button");
            redoButton = Classed(new Button(() => controller.Redo()) { text = text.redo }, "hm-button");
            deleteButton = Classed(new Button(() => controller.DeleteSelection()) { text = text.delete }, "hm-button");
            doorButton = Classed(new Button(() => controller.View.ToggleDoor(controller.Selection.Id)) { text = text.openClose }, "hm-button");
            foreach (var b in new[] { undoButton, redoButton, deleteButton, doorButton }) actions.Add(b);
            panel.Add(actions);

            var scroll = Classed(new ScrollView(), "hm-scroll");
            panel.Add(scroll);
            selection = Classed(new Label(), "hm-label");
            animation = Classed(new DropdownField(text.animation), "hm-animation");
            animation.RegisterValueChangedCallback(e => controller.SetSelectedAnimation(e.newValue));
            roomRow = Classed(new VisualElement(), "hm-room");
            roomName = Classed(new TextField(text.roomName) { maxLength = Room.MaxNameLength }, "hm-room-name");
            roomButton = Classed(new Button(SubmitName), "hm-button");
            roomName.RegisterCallback<FocusInEvent>(_ => controller.typing = true);
            roomName.RegisterCallback<FocusOutEvent>(_ => controller.typing = false);
            roomName.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) SubmitName();
                if (e.keyCode == KeyCode.Escape) { roomName.Blur(); controller.Select(Selection.None); }
            }, TrickleDown.TrickleDown);
            roomRow.Add(roomName);
            roomRow.Add(roomButton);
            message = Classed(Classed(new Label(), "hm-label"), "hm-message");
            catalog = new CatalogGrid(controller, text);
            help = Classed(Classed(new Label(), "hm-label"), "hm-help");
            foreach (var e in new VisualElement[] { selection, roomRow, animation, message, catalog, help }) scroll.Add(e);
            roomShown = null;
            Refresh();
        }

        void Refresh()
        {
            if (panel == null) return;
            bool active = controller.Active;
            panel.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            walk.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            for (int i = 0; i < tools.Length; i++) tools[i].EnableInClassList("hm-button--active", (int)controller.Tool == i);
            tools[(int)BuildTool.Room].style.display = controller.rooms ? DisplayStyle.Flex : DisplayStyle.None;
            tools[(int)BuildTool.Road].style.display = controller.roads ? DisplayStyle.Flex : DisplayStyle.None;
            tools[(int)BuildTool.Track].style.display = controller.tracks ? DisplayStyle.Flex : DisplayStyle.None;

            var h = controller.View.History;
            undoButton.SetEnabled(h.CanUndo);
            redoButton.SetEnabled(h.CanRedo);
            deleteButton.SetEnabled(!controller.Selection.IsNone);
            doorButton.SetEnabled(controller.Selection.Kind == SelectionKind.Opening
                && controller.View.Layout.Walls.SelectMany(w => w.Openings).FirstOrDefault(o => o.Id == controller.Selection.Id)?.Kind == OpeningKind.Door);

            selection.text = text.Selection(controller);
            var clips = controller.Selection.Kind == SelectionKind.PlacedObject ? controller.View.GetAnimations(controller.Selection.Id) : null;
            animation.style.display = clips is { Length: > 1 } ? DisplayStyle.Flex : DisplayStyle.None;
            if (clips is { Length: > 1 })
            {
                animation.choices = clips.ToList();
                animation.SetValueWithoutNotify(controller.View.GetAnimation(controller.Selection.Id));
            }
            // One name row for rooms and tracks: renaming the selected one, or naming a pending room or closed route.
            var s = controller.Selection;
            var layout = controller.View.Layout;
            var (editingId, editingName) = s.Kind == SelectionKind.Room && layout.Rooms.FirstOrDefault(r => r.Id == s.Id) is { } room ? (room.Id, room.Name)
                : s.Kind == SelectionKind.Track && layout.Tracks.FirstOrDefault(t => t.Id == s.Id) is { } track ? (track.Id, track.Name) : (null, null);
            bool namingTrack = controller.PendingRoute.Count > 0 && layout.CheckTrackRoute(controller.PendingRoute) == null;
            bool naming = controller.PendingRoom != null || namingTrack;
            roomRow.style.display = editingId != null || naming ? DisplayStyle.Flex : DisplayStyle.None;
            roomButton.text = editingId != null ? text.renameRoom : namingTrack ? text.createTrack : text.createRoom;
            var shown = editingId ?? (namingTrack ? $"new {string.Join(",", controller.PendingRoute)}" : naming ? $"new {controller.PendingRoom}" : null);
            if (shown != roomShown)
            {
                roomShown = shown;
                roomName.SetValueWithoutNotify(editingName ?? "");
                if (naming) roomName.schedule.Execute(() => roomName.Focus());
            }
            if (shown == null && controller.typing) { roomName.Blur(); controller.typing = false; }

            message.text = controller.Message;
            message.style.display = string.IsNullOrEmpty(controller.Message) ? DisplayStyle.None : DisplayStyle.Flex;
            catalog.style.display = controller.Tool == BuildTool.Object ? DisplayStyle.Flex : DisplayStyle.None;
            help.text = text.Help(controller.Tool);
        }

        void SubmitName()
        {
            bool done = controller.PendingRoom != null ? controller.CreateRoom(roomName.value)
                : controller.PendingRoute.Count > 0 ? controller.CreateTrack(roomName.value)
                : controller.Selection.Kind == SelectionKind.Track ? controller.RenameSelectedTrack(roomName.value)
                : controller.RenameSelectedRoom(roomName.value);
            if (done) roomName.Blur();
        }

        static T Classed<T>(T e, string cls) where T : VisualElement
        {
            e.AddToClassList(cls);
            return e;
        }
    }
}
