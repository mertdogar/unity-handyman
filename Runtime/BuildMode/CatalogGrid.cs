using System.Linq;
using UnityEngine.UIElements;

namespace Handyman
{
    // The catalog as a grid of tiles grouped by category; clicking one picks it for the Object tool. Add it to
    // any UI Toolkit panel. It refreshes itself while attached.
    public sealed class CatalogGrid : VisualElement
    {
        readonly BuildModeController controller;
        public BuildModeText Text;

        public CatalogGrid(BuildModeController controller, BuildModeText text = null)
        {
            this.controller = controller;
            Text = text ?? new BuildModeText();
            AddToClassList("hm-catalog");
            RegisterCallback<AttachToPanelEvent>(_ => { controller.StateChanged += Refresh; Refresh(); });
            RegisterCallback<DetachFromPanelEvent>(_ => controller.StateChanged -= Refresh);
        }

        public void Refresh()
        {
            Clear();
            var catalog = controller.View.Catalog;
            if (!catalog) { Add(Classed(new Label(Text.noCatalog), "hm-label")); return; }
            foreach (var group in catalog.placeables.GroupBy(p => string.IsNullOrEmpty(p.category) ? Text.otherCategory : p.category))
            {
                Add(Classed(new Label(group.Key), "hm-category"));
                var grid = Classed(new VisualElement(), "hm-grid");
                foreach (var p in group)
                {
                    var tile = Classed(new Button(() => controller.SetActivePlaceable(p)), "hm-tile");
                    tile.tooltip = p.againstWall ? Text.snapsAgainstWalls : "";
                    if (p.thumbnail) tile.Add(Classed(new Image { image = p.thumbnail }, "hm-thumb"));
                    tile.Add(Classed(new Label(Text.Name(p)), "hm-tile-label"));
                    tile.EnableInClassList("hm-tile--active", controller.ActivePlaceable == p);
                    grid.Add(tile);
                }
                Add(grid);
            }
        }

        static T Classed<T>(T e, string cls) where T : VisualElement
        {
            e.AddToClassList(cls);
            return e;
        }
    }
}
