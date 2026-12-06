using UnityEngine;

namespace Handyman
{
    // A Junction is the surface where roads meet at a node; its Id is the node's. A Track is a track's start line and arrow.
    public enum LayoutElementKind { Wall, Opening, PlacedObject, Road, Junction, Track }

    // Marks a built GameObject with the layout element it shows, so raycasts can find what was hit.
    [DisallowMultipleComponent]
    public sealed class LayoutElement : MonoBehaviour
    {
        public LayoutElementKind Kind { get; internal set; }
        public string Id { get; internal set; }
    }
}
