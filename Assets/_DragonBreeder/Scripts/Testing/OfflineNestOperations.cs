#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineNestOperations : NestOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        readonly Dictionary<string, (string key, string state, int maximum)> quotes = new Dictionary<string, (string, string, int)>();
        string QuoteState(NestOperationRequest r) => S.Gold + ":" + UnlockedHatchSlots + ":" +
            (r.kind == NestOperationKind.Hatching ? UnityEngine.JsonUtility.ToJson(S.Resources) :
                string.Join("|", (r.dragonIds ?? Array.Empty<string>()).Select(id => UnityEngine.JsonUtility.ToJson(S.Dragons.FirstOrDefault(d => d.instanceId == id))))) + ":" +
            string.Join("|", S.Jobs.Select(j => j.id));
        bool Valid(NestOperationRequest r)
        {
            if (r == null) return false;
            if (r.kind == NestOperationKind.Hatching) return r.hatchSlot >= 0 && r.hatchSlot < UnlockedHatchSlots && !S.Jobs.Any(j => j.label == "부화" && j.slot == r.hatchSlot) && r.eggQuantity == 1 && S.Resources.eggs.Any(e => e.grade == r.eggGrade && e.quantity > 0);
            if (r.kind == NestOperationKind.Breeding && S.Jobs.Any(j => j.label == "교배")) return false;
            var ids = r.dragonIds ?? Array.Empty<string>(); var ds = ids.Select(id => S.Dragons.FirstOrDefault(d => d.instanceId == id)).ToArray();
            if (ds.Length != (r.kind == NestOperationKind.Growth ? 1 : 2) || ids.Distinct().Count() != ids.Length || ds.Any(d => d == null || DragonUsage.InQuest(d.instanceId) || DragonUsage.InLoadout(d.instanceId))) return false;
            if (r.kind == NestOperationKind.Growth) return true;
            if (ds.Any(d => S.Protected(d))) return false;
            return S.Rank(ds[0].grade) >= 0 && ds[0].grade == ds[1].grade && (r.kind != NestOperationKind.Breeding || ds[0].grade != "S");
        }
        string QuoteKey(NestOperationRequest r) => r.kind + ":" + r.automatic + ":" + string.Join(",", r.dragonIds ?? Array.Empty<string>()) + ":" + r.eggGrade + ":" + r.eggQuantity + ":" + r.hatchSlot;
        int GrowthMaximum(NestOperationRequest r)
        {
            var dragon = S.Dragons.FirstOrDefault(d => d.instanceId == r.dragonIds?.FirstOrDefault());
            if (dragon == null) return 0;
            if (!DragonGrowthCost.TryGetBaseGold(dragon.grade, out int basis)) return 0;
            int count = 0, level = int.Parse(dragon.level); long spent = 0;
            while (count < 500 && level + count < NestGrowthRules.LevelCap(dragon.grade) && DragonGrowthCost.TryCalculate(basis, level + count, out long cost) && cost <= S.Gold - spent) { spent += cost; count++; }
            return count;
        }
        // Same grade-dependent equipment base as ordinary local growth.
        long GrowthTotal(NestOperationRequest r, int count)
        {
            var dragon = S.Dragons.FirstOrDefault(d => d.instanceId == r.dragonIds?.FirstOrDefault());
            if (dragon == null || count < 1) return 0;
            if (!DragonGrowthCost.TryGetBaseGold(dragon.grade, out int basis)) return 0;
            int level = int.Parse(dragon.level); long total = 0;
            for (int i = 0; i < count; i++) { if (!DragonGrowthCost.TryCalculate(basis, level + i, out long cost)) throw new InvalidOperationException("Invalid growth cost"); total += cost; }
            return total;
        }
        long ActionCost(NestOperationRequest r) => r.kind == NestOperationKind.Growth ? GrowthTotal(r, 1) :
            r.kind == NestOperationKind.Hatching && NestHatchingRules.TryGet(r.eggGrade, out int gold, out _) ? gold : 100;
        public override void Preview(NestOperationRequest r, Action<NestOperationPreview> done)
        {
            int maximum = r.kind == NestOperationKind.Growth ? GrowthMaximum(r) : 1;
            string id = Guid.NewGuid().ToString("N"); quotes[id] = (QuoteKey(r), QuoteState(r), maximum);
            done(new NestOperationPreview { maxAttempts = maximum, totalGoldCost = r.kind == NestOperationKind.Growth ? GrowthTotal(r, maximum) : ActionCost(r), canExecute = Valid(r) && maximum > 0, quoteId = id, hasGoldCost = true, goldCost = ActionCost(r), hasChance = true, chancePercent = S.Succeed ? 100 : 0,
                details = "" });
        }
        public override void Execute(NestOperationRequest r, string quoteId, Action<NestOperationResult> done)
            => S.Respond(() => ExecuteNow(r, quoteId, done));
        void ExecuteNow(NestOperationRequest r, string quoteId, Action<NestOperationResult> done)
        {
            int count = r.kind == NestOperationKind.Growth && r.automatic ? r.maxAttempts : 1;
            if (r.automatic && r.kind != NestOperationKind.Growth) { done(new NestOperationResult { details = "연속 실행을 지원하지 않습니다." }); return; }
            if (!quotes.TryGetValue(quoteId, out var q) || q.key != QuoteKey(r) || q.state != QuoteState(r) || !Valid(r) || count < 1 || count > q.maximum || !S.Spend(r.kind == NestOperationKind.Growth ? GrowthTotal(r, count) : ActionCost(r))) { done(new NestOperationResult { details = "재화 부족 또는 대상 변경" }); return; }
            quotes.Remove(quoteId); bool outcome = r.kind == NestOperationKind.Fusion; string text;
            var ds = (r.dragonIds ?? Array.Empty<string>()).Select(id => S.Dragons.First(d => d.instanceId == id)).ToArray();
            var rows = new List<BatchAttemptResult>(); string childId = null;
            if (r.kind == NestOperationKind.Growth)
            {
                int level = int.Parse(ds[0].level);
                long spent = GrowthTotal(r, count);
                DragonGrowthCost.TryGetBaseGold(ds[0].grade, out int basis);
                for (int i = 0; i < count; i++) { DragonGrowthCost.TryCalculate(basis, level + i, out long cost); rows.Add(new BatchAttemptResult { attempt = i + 1, succeeded = true,
                    beforeLevel = level + i, afterLevel = level + i + 1, goldSpent = cost }); }
                ds[0].level = (level + count).ToString();
                ds[0].investedGold = (long.Parse(ds[0].investedGold ?? "0") + spent).ToString();
                text = "드래곤 성장 " + count + "회";
            }
            else if (r.kind == NestOperationKind.Hatching)
            { S.Resources.eggs.First(e => e.grade == r.eggGrade).quantity--; S.Jobs.Add(new OfflineUiSession.TestNestJob { slot = r.hatchSlot, label = "부화", species = NestHatchingRules.SpeciesAt(UnityEngine.Random.Range(0, NestHatchingRules.SpeciesCount)), grade = r.eggGrade }); text = "알 부화를 시작했습니다."; }
            else if (r.kind == NestOperationKind.Breeding)
            {
                S.Dragons.RemoveAll(d => r.dragonIds.Contains(d.instanceId));
                S.AddDragon(ds[0].speciesId, OfflineUiSession.Grades[Math.Min(4, S.Rank(ds[0].grade) + (S.Succeed ? 1 : 0))]);
                var child = S.Dragons.Last(); childId = child.instanceId;
                DragonSkillValues.BreedInto(child, ds[0], ds[1], new[] {2,4,6,8,11}[S.Rank(child.grade)]);
                S.AddFunds((long)Math.Floor(ds.Sum(d => decimal.Parse(d.investedGold ?? "0")) * .7m));
                outcome = true; text = "드래곤 교배 결과";
            }
            else
            {
                S.Dragons.Remove(ds[1]); if (!S.Succeed) S.Dragons.Remove(ds[0]);
                else {
                    DragonSkillValues.FuseInto(ds[0], ds[1], new[] { 2, 4, 6, 8, 11 }[S.Rank(ds[0].grade)]);
                }
                text = S.Succeed ? "융합 성공 · 보조 드래곤 소모" : "융합 실패 · 주/보조 드래곤 소멸";
            }
            S.Publish(text); done(new NestOperationResult { dragonId = childId, jobStarted = r.kind == NestOperationKind.Hatching, attempted = rows.Count, attemptResults = rows.ToArray(), stoppedBy = "CHUNK_LIMIT", ok = true, hasOutcome = outcome || r.kind == NestOperationKind.Growth, succeeded = r.kind == NestOperationKind.Growth || S.Succeed, title = r.kind == NestOperationKind.Hatching ? "부화 결과" : r.kind == NestOperationKind.Breeding ? "교배 결과" : r.kind == NestOperationKind.Fusion ? "융합 결과" : "성장 결과", details = text });
        }
        public override NestJobView[] Jobs(NestOperationKind kind) => S.Jobs.Where(j => j.label == (kind == NestOperationKind.Breeding ? "교배" : "부화"))
            .Select(j => new NestJobView { id = j.id, slot = j.slot, eggGrade = j.grade, kind = kind, remainingSeconds = kind == NestOperationKind.Breeding ? 0 : j.remaining }).ToArray();
        private int unlockedHatchSlots = 1;
        public override int UnlockedHatchSlots => unlockedHatchSlots;
        public override bool CanUnlockHatchSlot(int slot) => slot == unlockedHatchSlots && slot > 0 && slot < QuestRules.SlotCount && S.Gold >= QuestRules.UnlockCost(slot);
        public override void UnlockHatchSlot(int slot, Action<NestOperationResult> complete)
        {
            if (!CanUnlockHatchSlot(slot) || !S.Spend(QuestRules.UnlockCost(slot))) {complete(new NestOperationResult {details="골드 또는 해금 순서를 확인하세요."});return;}
            unlockedHatchSlots++;S.Publish("부화 슬롯 해금");complete(new NestOperationResult {ok=true,details="부화 슬롯을 해금했습니다."});
        }
        public override void Claim(string jobId, Action<NestOperationResult> complete)
        {
            var job = S.Jobs.FirstOrDefault(j => j.id == jobId);
            if (job == null || (job.label != "교배" && job.remaining > 0)) { complete(new NestOperationResult { details = "작업이 완료되지 않았습니다." }); return; }
            S.Jobs.Remove(job);
            S.AddDragon(job.species, job.grade);
            var dragon = S.Dragons.Last();
            if (job.skillIds != null) dragon.skillIds = job.skillIds;
            S.Publish("작업 결과 수령");
            complete(new NestOperationResult { ok = true, hasOutcome = true, succeeded = job.succeeded, dragonId = dragon.instanceId });
        }
        // Uses the approved ruby unit; the offline job duration stays shortened.
        public override bool TryHatchSkipCost(string jobId, out long ruby)
        {
            var job = S.Jobs.FirstOrDefault(j => j.id == jobId && j.label == "부화");
            ruby = job == null ? 0 : NestHatchingRules.RubyCost(job.remaining);
            return ruby > 0;
        }
        public override void SkipHatching(string jobId, long maximumRuby, Action<NestOperationResult> complete)
        {
            S.Respond(() => {
                var job = S.Jobs.FirstOrDefault(j => j.id == jobId && j.label == "부화");
                if (job == null || !TryHatchSkipCost(jobId, out long ruby) || ruby > maximumRuby || !S.Spend(0, ruby))
                { complete(new NestOperationResult { details = "작업 상태 또는 루비를 확인하세요." }); return; }
                job.remaining = 0; S.Publish("부화 시간 단축");
                complete(new NestOperationResult { ok = true, jobStarted = true });
            });
        }
    }
}
#endif
