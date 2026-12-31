using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed class LocalQuestOperations : QuestOperations
    {
        private DragonBreederPlayerDataService S => DragonBreederPlayerDataService.Instance;
        public override DragonBreederQuest Snapshot
        {
            get
            {
                var data = S?.Data;
                var quest = QuestRules.Normalize(data?.Quest, id => data?.FindDragon(id));
                if (quest == null) return null;

                if (accrualAccount != data.PlayFabId || firstObservedUtc == 0)
                {
                    accrualAccount = data.PlayFabId;
                    sampledUtc = firstObservedUtc = Now;
                }

                double baseline = quest.lastAccrualUtc > 0 ? quest.lastAccrualUtc : firstObservedUtc;
                Accrue(quest, Math.Max(0, sampledUtc - baseline));
                return quest;
            }
        }
        public override bool CanClaimAd => false; // No verified ad SDK is installed.
        private float nextTick;
        private double sampledUtc, firstObservedUtc;
        private string accrualAccount;
        private string quoteId, requestId, revision;
        private QuestAction action;
        private int slotIndex;
        private string dragonId;
        private long quotedCost;
        private double Now => DragonBreederPlayerDataService.TimedJobUtc;

        private void Update()
        {
            if (S?.IsReady != true || Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1;
            var previous = Snapshot;
            double now = Now;
            bool advancing = now > sampledUtc && previous?.slots.Any(CanAccrue) == true;
            sampledUtc = Math.Max(sampledUtc, now);
            if (advancing) NotifyChanged();
        }

        private static bool CanAccrue(DragonBreederQuestSlot slot) =>
            slot.unlocked && !string.IsNullOrEmpty(slot.dragonId) && slot.productionSeconds < QuestRules.MaxSeconds;

        private static void Accrue(DragonBreederQuest quest, double elapsed)
        {
            if (elapsed <= 0) return;
            foreach (var slot in quest.slots.Where(CanAccrue))
            {
                double seconds = Math.Min(elapsed, Math.Max(0, QuestRules.MaxSeconds - slot.productionSeconds));
                if (seconds <= 0) continue;
                long old = (long)Math.Floor(slot.hourlyGold * slot.productionSeconds / 3600d);
                slot.productionSeconds += seconds;
                slot.accruedGold += (long)Math.Floor(slot.hourlyGold * slot.productionSeconds / 3600d) - old;
            }
        }
        private bool Save(DragonBreederQuest q, long delta)
        {
            q.dispatchSlots = q.slots.Select(slot => slot.dragonId).ToArray();
            q.revision = Guid.NewGuid().ToString("N");
            bool ok = S.ApplyLocalChanges(new[] { new DragonBreederDataChange { key = DragonBreederDataKeys.Quest, json = JsonUtility.ToJson(q) } }, delta);
            if (ok) NotifyChanged(); return ok;
        }
        private bool Valid(QuestRequest r)
        {
            var q = Snapshot;
            if (S?.CanUseLocalEconomy != true || q?.slots == null || r == null || r.slot < 0 || r.slot >= q.slots.Length) return false;
            var slot = q.slots[r.slot];
            switch (r.action)
            {
                case QuestAction.Claim: return slot.unlocked && slot.accruedGold > 0;
                case QuestAction.Recall: return slot.unlocked && !string.IsNullOrEmpty(slot.dragonId);
                case QuestAction.Unlock: return !slot.unlocked && slot.unlockCost > 0 && q.slots.Take(r.slot).All(s => s.unlocked);
                case QuestAction.Assign:
                    var d = S.Data.FindDragon(r.dragonId);
                    return slot.unlocked && d != null && !DragonUsage.InLoadout(r.dragonId) && !DragonUsage.InNest(r.dragonId) && !q.slots.Any(s => s.index != r.slot && s.dragonId == r.dragonId) && slot.dragonId != r.dragonId && QuestRules.HourlyGold(d) > 0;
                default: return false;
            }
        }
        public override void Preview(QuestRequest r, Action<QuestQuote> complete)
        {
            bool valid = Valid(r); quoteId = Guid.NewGuid().ToString("N"); requestId = r?.requestId; revision = Snapshot?.revision;
            action = r == null ? default : r.action; slotIndex = r?.slot ?? -1; dragonId = r?.dragonId;
            quotedCost = valid && r.action == QuestAction.Unlock ? Snapshot.slots[r.slot].unlockCost : 0;
            complete(new QuestQuote { canExecute = valid, quoteId = quoteId, revision = revision, goldCost = quotedCost, rewardGold = valid ? Snapshot.slots[r.slot].accruedGold : 0, details = valid ? "" : "대상 또는 보상 설정을 확인해 주세요." });
        }
        public override void Execute(QuestRequest r, string token, Action<QuestResult> complete)
        {
            if (token != quoteId || r == null || r.requestId != requestId || r.action != action || r.slot != slotIndex || r.dragonId != dragonId || Snapshot?.revision != revision || !Valid(r)) { complete(new QuestResult { message = "다시 확인해 주세요." }); return; }
            quoteId = null;
            if (DragonBreederPlayerDataService.UsesServerTimedJobs)
            {
                S.ExecuteTimedCommand("DB_ChangeDispatch", r.requestId,
                    new { r.requestId, r.slot, r.dragonId, action = r.action.ToString(), expectedRevision = revision }, result =>
                    {
                        sampledUtc = Now;
                        if (result.ok) NotifyChanged();
                        complete(new QuestResult { success = result.ok, message = result.ok ? "처리했습니다." : "파견 상태 또는 보유 골드를 다시 확인해 주세요." });
                    });
                return;
            }
            var q = Snapshot; var slot = q.slots[r.slot]; long delta = -quotedCost;
            if (r.action == QuestAction.Claim) { delta = slot.accruedGold; slot.accruedGold = 0; slot.productionSeconds = 0; }
            else if (r.action == QuestAction.Unlock) slot.unlocked = true;
            else if (r.action == QuestAction.Recall) { slot.dragonId = null; slot.hourlyGold = 0; }
            else {
                var d = S.Data.FindDragon(r.dragonId);
                slot.dragonId = r.dragonId; slot.hourlyGold = QuestRules.HourlyGold(d);
            }
            q.lastAccrualUtc = Math.Max(q.lastAccrualUtc, Now); bool ok = Save(q, delta); complete(new QuestResult { success = ok, message = ok ? "처리했습니다." : "재화 또는 저장 상태를 확인해 주세요." });
        }
    }
}
