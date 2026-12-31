using DragonBreeder.Backend;

namespace DragonBreeder.Lobby
{
    // Mirrors DB_SaveCharacterState slot/class validation; ownership remains server validated.
    public static class CharacterEquipmentRules
    {
        private static readonly string[] Slots = { "Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand" };

        public static bool CanEquip(DragonBreederEquipment item, string classId, int slotIndex)
        {
            if (item == null || slotIndex < 0 || slotIndex >= Slots.Length ||
                classId != "warrior" && classId != "archer" && classId != "wizard" && classId != "priest") return false;
            var definition = item.itemType?.ToLowerInvariant() switch {
                "sword" => ("Weapon", "warrior"), "bow" => ("Weapon", "archer"),
                "staff" => ("Weapon", "priest"), "wand" => ("Weapon", "wizard"),
                "helmet" => ("Helmet", "warrior|archer"), "hat" => ("Helmet", "wizard|priest"),
                "shield" => ("Offhand", "warrior"), "arrow" or "arrows" => ("Offhand", "archer"),
                "magicbook" => ("Offhand", "priest"), "magicorb" => ("Offhand", "wizard"),
                "gloves" => ("Gloves", "all"), "boots" => ("Boots", "all"),
                "necklace" => ("Necklace", "all"), "armor" => ("Armor", "all"),
                "ring" => ("Ring", "all"), _ => ((string)null, (string)null)
            };
            string slot = item.equipmentSlot?.ToLowerInvariant();
            if (slot == "head") slot = "helmet";
            string grade = item.grade?.ToUpperInvariant();
            return definition.Item1 != null && definition.Item1 == Slots[slotIndex] &&
                slot == definition.Item1.ToLowerInvariant() &&
                (grade == "D" || grade == "C" || grade == "B" || grade == "A" || grade == "S") &&
                (definition.Item2 == "all" || System.Array.IndexOf(definition.Item2.Split('|'), classId) >= 0);
        }
    }
}
