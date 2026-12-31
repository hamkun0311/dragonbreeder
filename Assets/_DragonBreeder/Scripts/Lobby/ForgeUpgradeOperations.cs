using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [Serializable]
    public sealed class ForgeUpgradePreview
    {
        public bool hasChance, hasGoldCost;
        public double chancePercent;
        public long goldCost;
        public bool canManual, canAutomatic;
        public string notice;
    }

    [Serializable]
    public sealed class ForgeUpgradeResult
    {
        public bool ok, targetDestroyed;
        public string message;
    }

    // Connect an existing authoritative implementation here. This UI does not
    // implement upgrading, consuming equipment/currency, or changing pity.
    public abstract class ForgeUpgradeOperations : MonoBehaviour
    {
        public abstract void Preview(string mainId, string materialOneId, string materialTwoId,
            Action<ForgeUpgradePreview> complete);
        // automatic is retained for API compatibility; callers pass false and providers reject true.
        public abstract void Execute(bool automatic, string mainId, string materialOneId, string materialTwoId,
            Action<ForgeUpgradeResult> complete);
    }
}
