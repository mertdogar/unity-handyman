using UnityEngine;

namespace Handyman
{
    [CreateAssetMenu(menuName = "Handyman/Wall Style", fileName = "WallStyle")]
    public sealed class WallStyle : ScriptableObject
    {
        [Tooltip("What walls store in their StyleId. Must be unique among the styles a LayoutView knows.")]
        public string id = "default";
        public Material wall, glass, sill, door;
        [Tooltip("Defaults for newly drawn walls.")]
        public float thickness = 0.2f, height = 2.7f;
    }
}
