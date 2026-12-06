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
        [Tooltip("Set on each road's collider. Its dynamic friction is the grip vehicles get on the road; empty uses Unity's default (0.6).")]
        public PhysicsMaterial physicsMaterial;
        [Tooltip("Default for newly drawn roads.")]
        public float width = 6;
    }
}
