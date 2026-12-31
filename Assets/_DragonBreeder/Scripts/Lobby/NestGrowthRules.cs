namespace DragonBreeder.Lobby
{
    public static class NestGrowthRules
    {
        // Normal growth only. S-grade transcendence is a separate operation.
        public static int LevelCap(string grade) => grade switch
        {
            "D" => 15, "C" => 30, "B" => 50, "A" => 70, "S" => 100, _ => 0
        };

        // Confirmed 2026-10-24; matches Data/DragonGrade.csv. Linear growth
        // relative to the Lv.1 base effect, using the same rate as HP/ATK.
        public static int SkillPercentPerLevel(string grade) => grade switch
        {
            "D" => 1, "C" => 2, "B" => 3, "A" => 4, "S" => 5, _ => 0
        };

        public static string GradeColor(string grade) => grade switch
        {
            "D" => "#505E69", "C" => "#146A34", "B" => "#2053A3",
            "A" => "#7C329F", "S" => "#805200", _ => "#505E69"
        };

        public static string PercentLabel(string grade) =>
            "<color=" + GradeColor(grade) + "><b>" + SkillPercentPerLevel(grade) + "%</b></color>";

        public static string SkillGrowthNotice(string grade)
        {
            if (SkillPercentPerLevel(grade) > 0)
                return "1회 성장 시 보유 스킬 효과가 " + PercentLabel(grade) + " 증가합니다.";
            return "보유 스킬 효과 증가율 · D " + PercentLabel("D") + "  C " + PercentLabel("C") +
                "  B " + PercentLabel("B") + "  A " + PercentLabel("A") + "  S " + PercentLabel("S");
        }
    }
}
