using System;

namespace DragonBreeder.Backend
{
    public static class DragonGrowthCost
    {
        public const decimal LinearCoefficient = 5m;
        public const decimal QuadraticCoefficient = 0.5m;
        public const string FormulaVersion = "quadratic-5-0.5-v1";
        public static bool TryGetBaseGold(string grade, out int basis) => EquipmentEnhancementPrices.TryGet(grade, out basis, out _);
        public static bool TryCalculate(long baseGold, int currentLevel, out long cost)
        {
            cost = 0;
            if (baseGold < 0 || currentLevel < 1) return false;
            decimal level = currentLevel;
            decimal calculated = decimal.Floor(baseGold + LinearCoefficient * level + QuadraticCoefficient * level * level);
            if (calculated > int.MaxValue) return false;
            cost = (long)calculated; return true;
        }
    }
}
