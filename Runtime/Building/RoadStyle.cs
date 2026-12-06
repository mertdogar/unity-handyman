using UnityEngine;

namespace Handyman
{
    [CreateAssetMenu(menuName = "Handyman/Road Style", fileName = "RoadStyle")]
    public sealed class RoadStyle : ScriptableObject
    {
        [Tooltip("What roads store in their StyleId. Must be unique among the road styles a LayoutView knows.")]
        public string id = "default";
        [Tooltip("The driving surface, the dashed centre line and the strips along both edges.")]
        public Material surface, markings, kerbs;
        [Tooltip("Default for newly drawn roads.")]
        public float width = 6;
    }
}
