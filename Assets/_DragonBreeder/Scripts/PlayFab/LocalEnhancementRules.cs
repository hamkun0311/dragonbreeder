using System;

namespace DragonBreeder.Backend
{
    /// <summary>Pure enhancement calculations. Prices are supplied by the configured master data.</summary>
    public static class LocalEnhancementRules
    {
        private static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        private static readonly int[] Chances = { 100, 75, 50, 25, 1 };
        private static readonly int[] LevelCaps = { 10, 20, 30, 50, int.MaxValue };
        private static readonly int[] OptionCaps = { 20, 40, 60, 100, int.MaxValue };

        public static int GradeIndex(string grade) => Array.IndexOf(Grades, grade);

        public static bool TryQuote(string grade, int level, int failures, long baseCost, long perLevel,
            out int chance, out long gold)
        {
            chance = 0; gold = 0;
            int index = GradeIndex(grade);
            if (index < 0 || level < 0 || level >= LevelCaps[index] || failures < 0 || failures > 100 ||
                baseCost < 0 || perLevel < 0) return false;
            try { gold = checked(baseCost + checked(perLevel * level)); }
            catch (OverflowException) { return false; }
            if (gold > int.MaxValue) return false;
            chance = Math.Min(100, Chances[index] + failures);
            return true;
        }

        public static bool TryIncreaseOption(string grade, int value, out int increased)
        {
            increased = value;
            int index = GradeIndex(grade);
            if (index < 0) return false;
            long result = (long)value + index + 1;
            if (result > int.MaxValue || result < int.MinValue) return false;
            increased = (int)Math.Min(OptionCaps[index], result);
            return true;
        }
    }
}
