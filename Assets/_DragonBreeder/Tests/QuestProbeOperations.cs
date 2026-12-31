#if UNITY_EDITOR
using System;
using System.Linq;
using DragonBreeder.Backend;
using DragonBreeder.Lobby;
namespace DragonBreeder.Tests
{
    // Deterministic Play Mode UI probe. No network calls, ads, or currency writes.
    public sealed class QuestProbeOperations : QuestOperations
    {
        public DragonBreederQuest state;
        public bool adReady = true, holdPreview;
        public int calls;
        public QuestRequest lastRequest;
        public QuestQuote lastQuote;
        public Action<QuestQuote> previewCompletion;
        public Action<QuestResult> completion;
        public override DragonBreederQuest Snapshot => state;
        public override bool CanClaimAd => adReady;
        public override void Preview(QuestRequest request, Action<QuestQuote> done)
        {
            lastQuote = new QuestQuote { canExecute = true, quoteId = Guid.NewGuid().ToString("N"), revision = state.revision,
                goldCost = request.action == QuestAction.Unlock ? QuestRules.UnlockCost(request.slot) : 0,
                rewardGold = request.slot >= 0 ? state.slots[request.slot].accruedGold : state.slots.Sum(s => s.accruedGold),
                details = "테스트 데이터 · 서버 호출 없음" };
            previewCompletion = done;
            if (!holdPreview) done(lastQuote);
        }
        public override void Execute(QuestRequest request, string quoteId, Action<QuestResult> done)
        {
            calls++; lastRequest = request; completion = done;
        }
        public void Publish() => NotifyChanged();
    }
}
#endif
