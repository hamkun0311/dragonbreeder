using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public enum ForgeEnchantMode { Manual, Automatic, Guaranteed }

    [Serializable]
    public sealed class ForgeEnchantOptionPreview
    {
        public string optionId;
        public string valueText;
        public bool possible;
    }

    [Serializable]
    public sealed class ForgeEnchantPreview
    {
        public ForgeEnchantOptionPreview[] options;
        public bool exactOptions;
        public bool hasChance;
        public double chancePercent;
        public bool hasGoldCost;
        public long goldCost;
        public bool hasRubyCost;
        public long rubyCost;
        public bool canManual;
        public bool canAutomatic; // Legacy serialized/API compatibility; automatic enchant is disabled.
        public bool canGuaranteed;
        public string notice;
    }

    [Serializable]
    public sealed class ForgeEnchantExecutionResult
    {
        public bool ok;
        public int attempts;
        public int successes;
        public int failures;
        public long goldSpent;
        public long rubySpent;
        public bool targetDestroyed;
        public string message;
        public string stopReason;
    }

    /// <summary>
    /// UI integration point for an existing authoritative enchant implementation.
    /// No implementation is supplied: the project currently has no enchant API.
    /// A provider must calculate previews, validate protection/currency, apply
    /// consumption/pity/destruction, and refresh PlayerData before completion.
    /// Automatic mode is retired; providers must reject that legacy enum value.
    /// </summary>
    public abstract class ForgeEnchantOperations : MonoBehaviour
    {
        public abstract void Preview(string mainEquipmentId, string materialEquipmentId,
            Action<ForgeEnchantPreview> complete);

        public abstract void Execute(ForgeEnchantMode mode, string mainEquipmentId,
            string materialEquipmentId, Action<ForgeEnchantExecutionResult> complete);
    }
}
