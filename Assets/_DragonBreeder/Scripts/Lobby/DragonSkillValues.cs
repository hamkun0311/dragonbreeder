using System;
using System.Globalization;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public static class DragonSkillValues
    {
        public static long BasePercent(DragonBreederDragon dragon, string id)
        {
            id = DragonSkillText.Canonical(id);
            if (!DragonSkillText.Skills(dragon).Contains(id)) return 0;
            long value = 100;
            foreach (var entry in dragon.skillValues ?? Array.Empty<DragonBreederDragonSkillValue>())
                if (entry != null && DragonSkillText.Canonical(entry.id) == id &&
                    long.TryParse(entry.basePercent, NumberStyles.Integer, CultureInfo.InvariantCulture, out long stored) && stored >= 100)
                    value = Math.Max(value, stored);
            return value;
        }

        public static long EffectivePercent(DragonBreederDragon dragon, string id)
        {
            id = DragonSkillText.Canonical(id);
            if (!DragonSkillText.Skills(dragon).Contains(id)) return 0;
            int.TryParse(dragon.level, out int level);
            int increase = NestGrowthRules.SkillPercentPerLevel(dragon.grade);
            long value = 0;
            foreach (var entry in dragon.skillValues ?? Array.Empty<DragonBreederDragonSkillValue>())
                if (entry != null && DragonSkillText.Canonical(entry.id) == id &&
                    long.TryParse(entry.basePercent, NumberStyles.Integer, CultureInfo.InvariantCulture, out long stored) && stored >= 100)
                    value = Math.Max(value, checked(stored + (long)Math.Max(0, level - Math.Max(1, entry.baseLevel)) * increase));
            return value > 0 ? value : checked(100L + (long)Math.Max(0, level - 1) * increase);
        }

        public static long InheritedPercent(string id, DragonBreederDragon first, DragonBreederDragon second) =>
            Math.Max(EffectivePercent(first, id), EffectivePercent(second, id));

        public static void BreedInto(DragonBreederDragon child, DragonBreederDragon first, DragonBreederDragon second, int cap)
            => InheritInto(child, first, second, cap, 1);

        public static void FuseInto(DragonBreederDragon main, DragonBreederDragon material, int cap)
        {
            int.TryParse(main.level, out int level);
            InheritInto(main, main, material, cap, Math.Max(1, level));
        }

        private static void InheritInto(DragonBreederDragon result, DragonBreederDragon first, DragonBreederDragon second, int cap, int baseLevel)
        {
            var union = DragonSkillText.Skills(first).Concat(DragonSkillText.Skills(second)).Distinct().ToArray();
            for (int i = union.Length - 1; i > 0; i--) {
                int other = UnityEngine.Random.Range(0, i + 1);
                string swap = union[i]; union[i] = union[other]; union[other] = swap;
            }
            var selected = union.Take(Math.Max(0, cap)).ToArray();
            // Read both inputs before changing result: fusion writes back into first.
            var values = selected.Select(id => new DragonBreederDragonSkillValue {
                id = id, basePercent = InheritedPercent(id, first, second).ToString(CultureInfo.InvariantCulture), baseLevel = baseLevel
            }).ToArray();
            result.skillIds = selected;
            result.skillValues = values;
        }
    }
}
