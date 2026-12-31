using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [Serializable]
    public sealed class CollectionEntry
    {
        public string id, species, stage, displayName;
        public int number;
        public Sprite thumbnail;
        [Tooltip("Optional. Assign a full illustration here when the art becomes available.")]
        public Sprite illustration;
    }

    [CreateAssetMenu(menuName = "DragonBreeder/Collection Catalog")]
    public sealed class CollectionCatalog : ScriptableObject
    {
        public CollectionEntry[] entries = Array.Empty<CollectionEntry>();
    }
}
