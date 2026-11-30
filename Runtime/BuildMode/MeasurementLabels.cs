using UnityEngine;
using UnityEngine.UIElements;

namespace Handyman
{
    // Floating wall lengths over the scene, from BuildModeController.Measurements. Add it to any UI Toolkit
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
            var list = controller && controller.Active ? controller.Measurements : System.Array.Empty<Measurement>();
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
                bool show = i < list.Count && cam && Vector3.Dot(list[i].World - cam.transform.position, cam.transform.forward) > 0;
                label.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, list[i].World, cam);
                label.text = Text.Measure(list[i]);
                label.style.left = p.x;
                label.style.top = p.y;
            }
        }
    }
}
