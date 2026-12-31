using UnityEngine;

namespace DragonBreeder.Lobby
{
    [CreateAssetMenu(menuName = "DragonBreeder/UI/Grade Slot Palette")]
    public sealed class GradeSlotPalette : ScriptableObject
    {
        public Sprite emptySlot;
        public Color empty = Color.white;
        public Color gradeD = new Color(.76f, .79f, .82f);
        public Color gradeC = new Color(.39f, .80f, .49f);
        public Color gradeB = new Color(.35f, .65f, 1f);
        public Color gradeA = new Color(.76f, .46f, 1f);
        public Color gradeS = new Color(1f, .77f, .27f);

        public Color ColorFor(string grade, bool occupied) => !occupied ? empty : grade?.Trim().ToUpperInvariant() switch
        {
            "D" => gradeD, "C" => gradeC, "B" => gradeB,
            "A" => gradeA, "S" => gradeS, _ => empty
        };
    }
}
