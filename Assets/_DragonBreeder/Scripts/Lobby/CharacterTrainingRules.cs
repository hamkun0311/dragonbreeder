using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using DragonBreeder.Backend;

namespace DragonBreeder.Lobby
{
    public static class CharacterTrainingRules
    {
        public sealed class Quote
        {
            public int level;
            public long current, next, cost;
            public long gain, baseCost, percent;
            public string costGrade;
        }
        private static string loadedCsv, costGrade;
        private static Dictionary<string, long> values;
        private static Dictionary<string, long> Read()
        {
            string csv = Resources.Load<TextAsset>("Data/GameBalance")?.text ?? "";
#if UNITY_EDITOR
            if (System.IO.File.Exists("Data/GameBalance.csv")) csv = System.IO.File.ReadAllText("Data/GameBalance.csv");
#endif
            if (values != null && loadedCsv == csv) return values;
            loadedCsv = csv; values = new Dictionary<string, long>(); costGrade = null;
            foreach (var line in csv.TrimStart('\uFEFF').Split(new[] {'\r','\n'}, StringSplitOptions.RemoveEmptyEntries)) {
                var fields = line.Split(',');
                if (fields.Length > 1 && fields[0] == "CHARACTER_TRAINING_COST_GRADE") costGrade = fields[1].Trim();
                if (fields.Length > 1 && long.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long number)) values[fields[0]] = number;
            }
            return values;
        }
        public static long? BaseValue(bool attack)
        {
            var data = Read();
            return data.TryGetValue(attack ? "CHARACTER_BASE_ATTACK" : "CHARACTER_BASE_HP", out long value) && value >= 0 ? value : (long?)null;
        }
        public static long? EquippedValue(long? unequipped, bool attack, IEnumerable<DragonBreederEquipment> equipment)
        {
            if (!unequipped.HasValue) return null;
            try {
                decimal percent = 0;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in equipment ?? Array.Empty<DragonBreederEquipment>()) {
                    if (item == null || string.IsNullOrEmpty(item.instanceId) || !seen.Add(item.instanceId)) continue;
                    foreach (var option in item.options ?? Array.Empty<DragonBreederEquipmentOption>())
                        if (option?.id == (attack ? "ATK_PERCENT" : "HP_PERCENT") &&
                            decimal.TryParse(option.value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value) && value >= 0)
                            percent = checked(percent + value);
                }
                // Sum percentages first: every item's contribution uses the same unequipped stat.
                return checked((long)decimal.Floor(unequipped.Value * (1 + percent / 100)));
            } catch (OverflowException) { return null; }
        }
        public static bool TryTotalCost(int start, int end, out long total)
        {
            total = 0;
            if (start < 0 || end < start) return false;
            Read();
            if (!DragonGrowthCost.TryGetBaseGold(costGrade, out int basis)) return false;
            for (int level = start; level < end; level++) {
                if (!DragonGrowthCost.TryCalculate(basis, level + 1, out long cost)) return false;
                total += cost;
                if (total > int.MaxValue) return false;
            }
            return true;
        }
        public static bool TryQuote(bool attack, string levelText, out Quote quote)
        {
            quote = null;
            if (!int.TryParse(levelText, out int level) || level < 0 || level == int.MaxValue) return false;
            var data = Read();
            if (!data.TryGetValue("CHARACTER_TRAINING_PERCENT_PER_LEVEL", out long percent) || percent <= 0 ||
                !BaseValue(attack).HasValue || !DragonGrowthCost.TryGetBaseGold(costGrade, out int basis) ||
                !DragonGrowthCost.TryCalculate(basis, level + 1, out long cost)) return false;
            try {
                decimal original = BaseValue(attack).Value;
                long current = checked((long)decimal.Floor(original * (1 + (decimal)percent * level / 100)));
                long next = checked((long)decimal.Floor(original * (1 + (decimal)percent * (level + 1) / 100)));
                quote = new Quote { level = level, current = current, next = next, cost = cost,
                    gain = next - current, baseCost = basis, percent = percent, costGrade = costGrade };
                return true;
            } catch (OverflowException) { return false; }
        }
    }
}
