using NUnit.Framework;
using UnityEngine;

namespace Handyman.Tests
{
    public class PlacementTests
    {
        Layout layout;
        static readonly Placeable Shelf = new() { id = "shelf", size = new Vector3(1, 2, 0.4f), againstWall = true };
        static readonly Placeable Table = new() { id = "table", size = new Vector3(1.6f, 0.75f, 0.9f) };

        [SetUp]
        public void SetUp()
        {
            var h = new LayoutHistory();
            h.Execute(new AddWall(new Vector2(0, 0), new Vector2(0, 6), 0.2f, 2.7f));
            layout = h.Layout;
        }

        [Test]
        public void AgainstWallItemsSitFlushOnTheCursorsSideFacingAway()
        {
            var (inside, rotIn) = Placement.Place(layout, Shelf, new Vector2(0.4f, 3), 0, Vector3.one, 0.25f, false);
            Assert.AreEqual(0.1f + 0.2f + 0.01f, inside.x, 1e-4);
            Assert.AreEqual(3f, inside.y, 1e-4);
            Assert.AreEqual(90f, rotIn, 1e-3);

            var (outside, rotOut) = Placement.Place(layout, Shelf, new Vector2(-0.4f, 3), 0, Vector3.one, 0.25f, false);
            Assert.AreEqual(-0.31f, outside.x, 1e-4);
            Assert.AreEqual(-90f, rotOut, 1e-3);
        }

        [Test]
        public void AgainstWallItemsStayWithinTheWallsLength()
        {
            var (p, _) = Placement.Place(layout, Shelf, new Vector2(0.3f, 0.1f), 0, Vector3.one, 0.25f, false);
            Assert.AreEqual(0.5f, p.y, 1e-4);
        }

        [Test]
        public void FreeStandingItemsSnapToTheGridAndKeepTheirRotation()
        {
            var (p, rot) = Placement.Place(layout, Table, new Vector2(2.13f, 1.4f), 30, Vector3.one, 0.25f, false);
            Assert.AreEqual(new Vector2(2.25f, 1.5f), p);
            Assert.AreEqual(30f, rot);
        }

        [Test]
        public void FreePlacementSkipsSnapping()
        {
            var raw = new Vector2(0.37f, 3.11f);
            Assert.AreEqual(raw, Placement.Place(layout, Shelf, raw, 10, Vector3.one, 0.25f, true).position);
        }

        [Test]
        public void StretchedItemsUseTheirScaledDepthAndWidth()
        {
            var (p, _) = Placement.Place(layout, Shelf, new Vector2(0.4f, 0.1f), 0, new Vector3(2, 1, 1.5f), 0.25f, false);
            Assert.AreEqual(0.1f + 0.3f + 0.01f, p.x, 1e-4, "depth 0.4 × 1.5");
            Assert.AreEqual(1f, p.y, 1e-4, "half width 1 × 2 / 2 keeps it inside the wall");
        }

        [Test]
        public void DefaultInputHasEveryAction()
        {
            var input = new BuildInput(null);
            foreach (var n in BuildInput.Names) Assert.NotNull(input.Asset.FindAction(n), n);
            Object.DestroyImmediate(input.Asset);
        }
    }
}
