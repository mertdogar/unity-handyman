using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Handyman
{
    // Floating wall lengths, room names and track names over the scene, from BuildModeController.Measurements, RoomLabels and TrackLabels. Add it to any UI Toolkit
    // panel's root; it fills the panel, ignores the pointer and updates itself every frame while attached.
    public sealed class MeasurementLabels : VisualElement
    {
        readonly BuildModeController controller;
        public BuildModeText Text;

        public MeasurementLabels(BuildModeController controller, BuildModeText text = null)
        {
            this.controller = controller;
            Text = text ?? new BuildModeText();
            pickingMode = PickingMode.Ignore;
            AddToClassList("hm-measures");
            this.StretchToParentSize();
            schedule.Execute(Tick).Every(0);
        }

        void Tick()
        {
            if (panel == null) return;
            bool on = controller && controller.Active;
            var list = new List<(Vector3 world, string text, string kind, bool open)>();
            if (on)
            {
                foreach (var m in controller.Measurements) list.Add((m.World, Text.Measure(m), null, false));
                foreach (var r in controller.RoomLabels) list.Add((r.World, Text.Label(r), "room", r.Open));
                foreach (var t in controller.TrackLabels) list.Add((t.World, Text.Label(t), "track", t.Open));
            }
            var cam = controller ? controller.ViewCamera : null;
            while (childCount < list.Count)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("hm-measure");
                Add(l);
            }
            for (int i = 0; i < childCount; i++)
            {
                var label = (Label)this[i];
                bool show = i < list.Count && cam && Vector3.Dot(list[i].world - cam.transform.position, cam.transform.forward) > 0;
                label.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                foreach (var kind in new[] { "room", "track" })
                {
                    label.EnableInClassList($"hm-{kind}-label", list[i].kind == kind);
                    label.EnableInClassList($"hm-{kind}-label--open", list[i].kind == kind && list[i].open);
                }
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, list[i].world, cam);
                label.text = list[i].text;
                label.style.left = p.x;
                label.style.top = p.y;
            }
        }
    }
}
