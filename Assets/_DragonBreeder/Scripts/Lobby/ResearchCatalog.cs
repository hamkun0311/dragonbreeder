using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [Serializable]
    public sealed class ResearchDefinition
    {
        public string id, displayName, grade;
        [TextArea] public string description;
        public Sprite icon;
    }

    [CreateAssetMenu(menuName = "DragonBreeder/Research Catalog")]
    public sealed class ResearchCatalog : ScriptableObject
    {
        public ResearchDefinition[] entries = Array.Empty<ResearchDefinition>();
    }
}
