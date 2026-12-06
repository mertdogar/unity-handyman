using UnityEngine;

namespace Handyman
{
    public enum LayoutElementKind { Wall, Opening, PlacedObject, Road }

    // Marks a built GameObject with the layout element it shows, so raycasts can find what was hit.
    [DisallowMultipleComponent]
    public sealed class LayoutElement : MonoBehaviour
    {
        public LayoutElementKind Kind { get; internal set; }
        public string Id { get; internal set; }
    }
}
