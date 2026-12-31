using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public enum QuestAction { Assign, Recall, Unlock, Claim, ClaimAd, ClaimAll, ClaimAllAd }

    public sealed class QuestRequest
    {
        public QuestAction action;
        public int slot;
        public string dragonId;
        public string requestId = Guid.NewGuid().ToString("N");
    }

    public sealed class QuestQuote
    {
        public bool canExecute;
        public string quoteId, revision, details;
        public long goldCost, rewardGold;
    }

    public sealed class QuestResult
    {
        public bool success;
        public string message;
    }

    // The authoritative provider owns clock reconciliation, idempotency, and ad validation.
    // ClaimAd must grant nothing and reset nothing when the ad is cancelled or unverified.
    // Execute applies server data BEFORE invoking completion. Never mutate balances in UI.
    public abstract class QuestOperations : MonoBehaviour
    {
        public abstract DragonBreederQuest Snapshot { get; }
        public abstract bool CanClaimAd { get; }
        public event Action Changed;
        protected void NotifyChanged() => Changed?.Invoke();
        public abstract void Preview(QuestRequest request, Action<QuestQuote> completion);
        public abstract void Execute(QuestRequest request, string quoteId, Action<QuestResult> completion);
    }

    public static class QuestRules
    {
        public const int SlotCount = 6;
        public const int MaxSeconds = 12 * 60 * 60;
        private static readonly long[] UnlockCosts = { 0, 3000, 10000, 30000, 100000, 300000 };
        public static long UnlockCost(int slot) => slot >= 0 && slot < SlotCount ? UnlockCosts[slot] : 0;
        // Older accounts store only dispatchSlots. Build a stable view without
        // changing the player's document or awarding untracked production time.
        public static DragonBreederQuest Normalize(DragonBreederQuest quest, Func<string, DragonBreederDragon> findDragon)
        {
            if (quest == null) return null;
            var existing = quest.slots ?? Array.Empty<DragonBreederQuestSlot>();
            quest.slots = Enumerable.Range(0, SlotCount).Select(index => {
                var saved = existing.FirstOrDefault(slot => slot != null && slot.index == index);
                if (saved != null) return saved;
                string id = index < (quest.dispatchSlots?.Length ?? 0) ? quest.dispatchSlots[index] : null;
                return new DragonBreederQuestSlot {
                    index = index, unlocked = index == 0 || !string.IsNullOrEmpty(id),
                    dragonId = id, unlockCost = UnlockCost(index),
                    hourlyGold = string.IsNullOrEmpty(id) ? 0 : HourlyGold(findDragon?.Invoke(id))
                };
            }).ToArray();
            quest.schemaVersion = 2;
            return quest;
        }
        public static long HourlyGold(DragonBreederDragon dragon)
        {
            if (dragon == null || !int.TryParse(dragon.level, out int level) || level < 1) return 0;
            decimal multiplier = dragon.grade switch { "D" => 1m, "C" => 1.5m, "B" => 2m, "A" => 3m, "S" => 5m, _ => 0m };
            return (long)Math.Floor(50m * multiplier * (1m + 0.02m * (level - 1)));
        }
        public static long AdGold(long gold) => gold <= 0 ? 0 : checked(gold + gold / 2);
    }
}
