using System;

namespace DragonBreeder.Lobby
{
    public static class ForgeOptionText
    {
        public const string AddedColor = "#16813D";

        public static string Name(EquipmentSelectionPopup source, string id, out string unit)
        {
            foreach (var entry in source?.optionNames ?? Array.Empty<EquipmentSelectionPopup.OptionName>())
                if (entry.id == id) { unit = entry.unit; return entry.name; }
            unit = "";
            return id;
        }

        public static string Added(string text) => text;
    }
}
