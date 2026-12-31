using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [CreateAssetMenu(menuName = "DragonBreeder/Character Icon Catalog")]
    public sealed class CharacterUiIconCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public string iconId; public Sprite sprite; }
        public Entry[] equipment;
        public Entry[] dragons;
        [Header("강화 광물 이미지 (등급별)")]
        public Sprite mineralD, mineralC, mineralB, mineralA, mineralS;
        [Header("순정 알 이미지 (등급별)")]
        public Sprite eggD, eggC, eggB, eggA, eggS;

        public Sprite EggFor(string grade) => grade?.Trim().ToUpperInvariant() switch
        {
            "D" => eggD, "C" => eggC, "B" => eggB, "A" => eggA, "S" => eggS, _ => null
        };

        public Sprite MineralFor(string grade) => grade?.Trim().ToUpperInvariant() switch
        {
            "D" => mineralD, "C" => mineralC, "B" => mineralB, "A" => mineralA, "S" => mineralS, _ => null
        };

        public Sprite Equipment(string id) => Find(equipment, id);
        public static string DragonKey(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            id = id.Trim().ToLowerInvariant();
            if (id.StartsWith("lightning_", StringComparison.Ordinal)) id = "thunder_" + id.Substring(10);
            return id;
        }

        public Sprite Dragon(string id)
        {
            id = DragonKey(id);
            if (id == null) return null;
            foreach (var entry in dragons ?? Array.Empty<Entry>())
                if (DragonKey(entry.id) == id) return entry.sprite;
            return null;
        }

        public Sprite EquipmentFor(string itemType, string grade)
        {
            string type = CanonicalEquipmentType(itemType);
            if (string.IsNullOrEmpty(type) || string.IsNullOrEmpty(grade)) return null;
            string catalogType = type.ToUpperInvariant();
            if (catalogType == "MAGICBOOK") catalogType = "BOOK";
            else if (catalogType == "MAGICORB") catalogType = "ORB";
            string id = "EQ_" + catalogType + "_" + grade.Trim().ToUpperInvariant();
            foreach (Entry entry in equipment ?? Array.Empty<Entry>())
                if (string.Equals(entry.id, id, StringComparison.OrdinalIgnoreCase)) return entry.sprite;
            return null;
        }

        public static string CanonicalEquipmentType(string value) =>
            string.Equals(value, "arrows", StringComparison.OrdinalIgnoreCase) ? "Arrow" : value?.Trim();

        public static string CanonicalEquipmentSlot(string value) =>
            string.Equals(value, "head", StringComparison.OrdinalIgnoreCase) ? "Helmet" : value?.Trim();

        private static Sprite Find(Entry[] entries, string id)
        {
            if (entries == null || string.IsNullOrEmpty(id)) return null;
            foreach (Entry entry in entries)
                if (entry.id == id) return entry.sprite;
            return null;
        }
    }
}
