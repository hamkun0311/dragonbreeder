using System;

namespace DragonBreeder.Lobby
{
    // Values also serve as the int arguments of UI Button.onClick filters.
    public enum ForgeSaleItemType { All = 0, Equipment = 1, Mineral = 2, Egg = 3 }

    [Serializable]
    public sealed class ForgeSaleItem
    {
        public ForgeSaleItemType kind;
        public string instanceId;
        public string resourceId;
        public string grade;
        public int quantity;

        // Stacks have their own identity; they are never equipment instance IDs.
        public string Key => kind == ForgeSaleItemType.Equipment ? "equipment:" + instanceId :
            ((int)kind) + ":" + (grade ?? "").Length + ":" + grade + ":" + resourceId;

        public ForgeSaleItem Copy(int count) => new ForgeSaleItem
        {
            kind = kind, instanceId = instanceId, resourceId = resourceId, grade = grade, quantity = count
        };
    }
}
