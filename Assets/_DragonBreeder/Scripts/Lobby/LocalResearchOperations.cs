using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed class LocalResearchOperations : ResearchOperations
    {
        public const string DocumentKey = "DB_Research_v1";
        [Serializable] public sealed class Levels { public int schemaVersion = 1; public Entry[] entries = Array.Empty<Entry>(); }
        [Serializable] public sealed class Entry { public string id; public int level; }
        private DragonBreederPlayerDataService S => DragonBreederPlayerDataService.Instance;
        private string Revision => S?.Data.DocumentJson(DocumentKey) ?? "new";
        public override ResearchState[] Snapshot
        {
            get {
                var catalog = GetComponent<ResearchScreenController>()?.catalog;
                return (catalog?.entries ?? Array.Empty<ResearchDefinition>()).Select(d => State(d.id)).ToArray();
            }
        }
        private ResearchState State(string id)
        {
            var result = new ResearchState { id = id, revision = Revision, notice = "연구 비용 설정이 필요합니다." };
            if (S?.CanUseLocalEconomy != true) return result;
            // Legacy opaque research records need an explicit migration instead of guessing levels.
            if (S.Data.DocumentJson(DocumentKey) == null && S.Data.Progress?.research?.Length > 0) { result.notice = "기존 연구 데이터 변환이 필요합니다."; return result; }
            var levels = S.Data.Read<Levels>(DocumentKey) ?? new Levels();
            int level = levels.entries.FirstOrDefault(e => e.id == id)?.level ?? 0; result.level = level;
            var rule = S.LocalMaster?["research"]?[id]; var steps = rule?["steps"];
            if (steps == null || level < 0 || steps.Type != Newtonsoft.Json.Linq.JTokenType.Array) return result;
            result.currentEffect = level == 0 ? (string)rule["initialEffect"] : level <= steps.Count() ? (string)steps[level - 1]["effect"] : null;
            if (level >= steps.Count()) { result.maxLevel = true; result.notice = "최대 연구 단계입니다."; return result; }
            var step = steps[level];
            if (!int.TryParse((string)step["fragments"], out int fragments) || fragments < 0 || !long.TryParse((string)step["gold"], out long gold) || gold < 0 || gold > int.MaxValue) return result;
            result.requiredFragments = fragments; result.goldCost = gold; result.nextEffect = (string)step["effect"]; result.hasQuote = result.nextEffect != null; result.canResearch = result.hasQuote; result.notice = "";
            return result;
        }
        public override void Execute(string id, string revision, Action<ResearchResult> complete)
        {
            var state = State(id);
            if (!state.canResearch || state.revision != revision || S.Data.Gold < state.goldCost) { complete(new ResearchResult { message = "연구 설정 또는 재화를 확인해 주세요." }); return; }
            var resources = S.Data.Resources; var stacks = resources?.scrollFragments?.Where(s => s.resourceId == id).ToArray();
            if (stacks == null || stacks.Any(s => s.quantity < 0) || stacks.Sum(s => (long)s.quantity) < state.requiredFragments) { complete(new ResearchResult { message = "스크롤 조각이 부족합니다." }); return; }
            int remaining = state.requiredFragments;
            foreach (var stack in stacks) { int taken = Math.Min(stack.quantity, remaining); stack.quantity -= taken; remaining -= taken; }
            var levels = S.Data.Read<Levels>(DocumentKey) ?? new Levels(); var entry = levels.entries.FirstOrDefault(e => e.id == id);
            if (entry == null) { entry = new Entry { id = id }; levels.entries = levels.entries.Concat(new[] { entry }).ToArray(); }
            entry.level++;
            bool ok = S.ApplyLocalChanges(new[] { new DragonBreederDataChange { key = DocumentKey, json = JsonUtility.ToJson(levels) }, new DragonBreederDataChange { key = DragonBreederDataKeys.Resources, json = JsonUtility.ToJson(resources) } }, -state.goldCost);
            if (ok) NotifyChanged(); complete(new ResearchResult { success = ok, message = ok ? "연구를 완료했습니다." : "연구를 처리할 수 없습니다." });
        }
    }
}
