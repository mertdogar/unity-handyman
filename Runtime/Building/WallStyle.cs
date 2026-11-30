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

        // Models are stretched so their renderers' bounds fill each opening. Author them with X along the wall,
        // Y up and Z through it, and give them no colliders: Handyman adds its own.
        [Header("Models (optional)")]
        [Tooltip("Replaces the generated glass and sill. Fills each window's hole.")]
        public GameObject windowPrefab;
        [Tooltip("The leaf that swings, hinged on its -X side. Fills each door's width and height; keeps its own depth up to the wall's thickness.")]
        public GameObject doorPrefab;
        [Tooltip("Stays still in each doorway, e.g. a frame or trim. Fills the door's hole.")]
        public GameObject doorFramePrefab;
    }
}
