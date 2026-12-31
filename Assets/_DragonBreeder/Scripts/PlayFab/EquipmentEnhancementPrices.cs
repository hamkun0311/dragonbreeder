using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonBreeder.Backend
{
    public static class EquipmentEnhancementPrices
    {
        private static string loaded;
        private static Dictionary<string, (int basis, int increase)> prices;
        public static bool TryGet(string grade, out int basis, out int increase)
        {
            basis = increase = 0;
            string csv;
#if UNITY_EDITOR
            csv = System.IO.File.Exists("Data/EquipmentGrade.csv") ? System.IO.File.ReadAllText("Data/EquipmentGrade.csv") : null;
#else
            csv = Resources.Load<TextAsset>("Data/EquipmentGrade")?.text;
#endif
            if (string.IsNullOrWhiteSpace(csv)) return false;
            if (loaded != csv)
            {
                var parsed = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase);
                var lines = csv.TrimStart('\uFEFF').Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var headers = lines[0].Split(',');
                int g = Array.IndexOf(headers, "grade"), b = Array.IndexOf(headers, "enhancementBaseGold"), p = Array.IndexOf(headers, "enhancementGoldPerLevel");
                if (g < 0 || b < 0 || p < 0) return false;
                for (int i = 1; i < lines.Length; i++)
                {
                    var values = lines[i].Split(',');
                    if (values.Length <= Math.Max(g, Math.Max(b, p)) || !int.TryParse(values[b], out int baseGold) || !int.TryParse(values[p], out int increment) || baseGold < 0 || increment < 0) return false;
                    parsed.Add(values[g], (baseGold, increment));
                }
                prices = parsed; loaded = csv;
            }
            if (grade == null || prices == null || !prices.TryGetValue(grade, out var rule)) return false;
            basis = rule.basis; increase = rule.increase; return true;
        }
    }
}
