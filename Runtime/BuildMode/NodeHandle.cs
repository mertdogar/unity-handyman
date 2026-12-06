using UnityEngine;

namespace Handyman
{
    // A Build-mode handle for dragging a node, or, with a RoadId, that road's handle at the node.
    public sealed class NodeHandle : MonoBehaviour
    {
        public string Id { get; internal set; }
        public string RoadId { get; internal set; }
    }
}
