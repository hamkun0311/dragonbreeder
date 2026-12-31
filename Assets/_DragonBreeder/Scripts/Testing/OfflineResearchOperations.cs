#if UNITY_EDITOR
using System;
using System.Linq;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineResearchOperations : ResearchOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        public override ResearchState[] Snapshot => S.ResearchCatalog.entries.Select(d => { int level = S.ResearchLevels[d.id]; return new ResearchState {
            id = d.id, revision = "offline-" + S.Revision, level = level, requiredFragments = level * 20, goldCost = level * 100,
            currentEffect = "+" + level * 5 + "%", nextEffect = "+" + (level + 1) * 5 + "%", hasQuote = true, canResearch = level < 5, maxLevel = level >= 5, notice = "" }; }).ToArray();
        void OnEnable() { S.Changed += NotifyChanged; }
        void OnDisable() { if (S != null) S.Changed -= NotifyChanged; }
        public override void Execute(string id, string revision, Action<ResearchResult> done)
        {
            var state = Snapshot.FirstOrDefault(d => d.id == id); var stack = S.Resources.scrollFragments.FirstOrDefault(r => r.resourceId == id);
            if (state == null || !state.canResearch || state.revision != revision || stack == null || stack.quantity < state.requiredFragments || !S.Spend(state.goldCost)) { done(new ResearchResult { message = "재화 부족 또는 연구 상태 변경" }); return; }
            stack.quantity -= state.requiredFragments; S.ResearchLevels[id]++; S.Publish("스크롤 연구 모의 완료"); done(new ResearchResult { success = true, message = "연구를 완료했습니다." });
        }
    }
}
#endif
