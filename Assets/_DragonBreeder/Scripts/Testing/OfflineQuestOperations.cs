#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineQuestOperations : QuestOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        readonly Dictionary<string, (QuestQuote quote, string request)> quotes = new Dictionary<string, (QuestQuote, string)>();
        public override DragonBreederQuest Snapshot => S.Quest;
        public override bool CanClaimAd => true;
        void OnEnable() { S.Changed += NotifyChanged; }
        void OnDisable() { if (S != null) S.Changed -= NotifyChanged; }
        bool Valid(QuestRequest r)
        {
            if (r == null || r.slot < 0 || r.slot >= 6) return false; var slot = Snapshot.slots[r.slot];
            switch (r.action)
            {
                case QuestAction.Unlock: return !slot.unlocked && Snapshot.slots.Take(r.slot).All(x => x.unlocked);
                case QuestAction.Assign: return slot.unlocked && S.Dragons.Any(d => d.instanceId == r.dragonId) && !DragonUsage.InLoadout(r.dragonId) && !DragonUsage.InNest(r.dragonId) && !Snapshot.slots.Any(x => x.dragonId == r.dragonId);
                case QuestAction.Recall: return slot.unlocked && !string.IsNullOrEmpty(slot.dragonId);
                case QuestAction.Claim: case QuestAction.ClaimAd: return slot.unlocked && slot.accruedGold > 0;
                default: return false;
            }
        }
        public override void Preview(QuestRequest r, Action<QuestQuote> done)
        {
            var q = new QuestQuote { canExecute = Valid(r), quoteId = Guid.NewGuid().ToString("N"), revision = Snapshot.revision,
                goldCost = r.action == QuestAction.Unlock ? QuestRules.UnlockCost(r.slot) : 0,
                rewardGold = r.slot >= 0 && r.slot < 6 ? Snapshot.slots[r.slot].accruedGold : 0, details = "" };
            if (r.action == QuestAction.ClaimAd) q.rewardGold = QuestRules.AdGold(q.rewardGold);
            quotes[q.quoteId] = (q, r.requestId); done(q);
        }
        public override void Execute(QuestRequest r, string quoteId, Action<QuestResult> done)
        {
            if (!quotes.TryGetValue(quoteId, out var saved) || saved.request != r.requestId || saved.quote.revision != Snapshot.revision || !Valid(r)) { done(new QuestResult { message = "새 확인이 필요합니다." }); return; }
            quotes.Remove(quoteId);
            if (r.action == QuestAction.ClaimAd && S.CancelAds) { done(new QuestResult { message = "광고가 취소되어 누적 보상이 유지됩니다." }); return; }
            if (!S.Spend(saved.quote.goldCost)) { done(new QuestResult { message = "골드 부족" }); return; }
            var slot = Snapshot.slots[r.slot];
            if (r.action == QuestAction.Unlock) slot.unlocked = true;
            else if (r.action == QuestAction.Assign || r.action == QuestAction.Recall) { slot.dragonId = r.action == QuestAction.Assign ? r.dragonId : null; slot.hourlyGold = QuestRules.HourlyGold(S.Dragons.FirstOrDefault(d => d.instanceId == slot.dragonId)); }
            else { S.AddFunds(saved.quote.rewardGold); slot.accruedGold = 0; slot.productionSeconds = 0; }
            S.Publish("퀘스트 모의 " + r.action); done(new QuestResult { success = true, message = r.action == QuestAction.Unlock ? "슬롯을 해금했습니다." : r.action == QuestAction.Assign ? "드래곤을 파견했습니다." : r.action == QuestAction.Recall ? "드래곤을 회수했습니다." : "보상을 받았습니다." });
        }
    }
}
#endif
