using System;
using System.Collections.Generic;
using UnityEngine;

namespace Handyman
{
    [Serializable]
    public sealed class Placeable
    {
        [Tooltip("What placed objects store in their PlaceableId. Keep it stable once layouts are saved.")]
        public string id;
        public string displayName, category;
        public GameObject prefab;
        [Tooltip("Footprint width (X), height (Y) and depth (Z) in metres, centred on the prefab's origin at floor level.")]
        public Vector3 size = Vector3.one;
        [Tooltip("Its back (-Z) sits flush against the nearest wall when placed.")]
        public bool againstWall;
        public Texture2D thumbnail;
    }

    [CreateAssetMenu(menuName = "Handyman/Catalog", fileName = "Catalog")]
    public sealed class Catalog : ScriptableObject
    {
        public List<Placeable> placeables = new();
        public Placeable Find(string id) => placeables.Find(p => p.id == id);
    }
}
