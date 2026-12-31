using System;

namespace DragonBreeder.Lobby
{
    // Approved 2026-11-04. Keep the CloudScript rules response in sync.
    public static class NestHatchingRules
    {
        public const int SecondsPerRuby = 600;
        private static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        private static readonly int[] Gold = { 100, 300, 1000, 3000, 15000 };
        private static readonly int[] Seconds = { 180, 900, 3600, 14400, 43200 };
        private static readonly string[] Species = { "fire", "ice", "thunder", "gold", "wind", "water", "earth", "dark", "silver", "fog", "time" };

        public static bool TryGet(string grade, out int gold, out int seconds)
        {
            int rank = Array.IndexOf(Grades, grade);
            gold = rank < 0 ? 0 : Gold[rank]; seconds = rank < 0 ? 0 : Seconds[rank];
            return rank >= 0;
        }
        public static string SpeciesAt(int index) => Species[index];
        public static int SpeciesCount => Species.Length;
        public static long RubyCost(double remainingSeconds) => remainingSeconds > 0 && !double.IsInfinity(remainingSeconds) && !double.IsNaN(remainingSeconds)
            ? (long)Math.Ceiling(remainingSeconds / SecondsPerRuby) : 0;
    }
}
