using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed partial class LocalNestOperations
    {
        private static readonly int[] breedingGold = { 50, 250, 1000, 4000 };
        private string timedQuote, timedKey, timedFingerprint;
        private long Now => (long)DragonBreederPlayerDataService.TimedJobUtc;
        private bool JobsSupported => S?.LocalMaster?["localCapabilities"]?["nestJobs"]?.Type == JTokenType.Boolean &&
            (bool)S.LocalMaster["localCapabilities"]["nestJobs"];
        private DragonBreederNest State()
        {
            string json = S?.Data?.DocumentJson(DragonBreederDataKeys.Nest);
            if (json == null) return new DragonBreederNest();
            var state = S.Data.Read<DragonBreederNest>(DragonBreederDataKeys.Nest);
            if (state?.schemaVersion != 1 || state.jobs == null || state.unlockedHatchSlots > QuestRules.SlotCount) return null;
            state.unlockedHatchSlots = Math.Max(1, state.unlockedHatchSlots);
            var hatch = state.jobs.Where(j => j?.kind == NestOperationKind.Hatching.ToString()).ToArray();
            if (hatch.Any(j => j.slot < 0 || j.slot >= state.unlockedHatchSlots) || hatch.Select(j => j.slot).Distinct().Count() != hatch.Length) return null;
            return state;
        }
        private string TimedFingerprint => Fingerprint + ":" + S.Data.DocumentJson(DragonBreederDataKeys.Resources) + ":" +
            S.Data.DocumentJson(DragonBreederDataKeys.Nest) + ":" + S.LocalMaster?.ToString(Newtonsoft.Json.Formatting.None);

        public override NestJobView[] Jobs(NestOperationKind kind) => (State()?.jobs ?? Array.Empty<DragonBreederNestJob>())
            .Where(j => j != null && j.kind == kind.ToString()).Select(j => new NestJobView {
                id = j.id, slot = j.slot, eggGrade = j.reward?.grade, kind = kind, remainingSeconds = kind == NestOperationKind.Breeding ? 0 : Math.Max(0, j.completedAtUtc - Now)
            }).ToArray();

        private bool TimedInputs(NestOperationRequest r, out DragonBreederDragon[] parents, out long cost, out int seconds, out string error)
        {
            parents = null; cost = 0; seconds = 0; error = "작업 정보를 확인할 수 없습니다.";
            if (S?.CanUseLocalEconomy != true) { error = S?.LocalEconomyStatus; return false; }
            if (!JobsSupported && r?.kind != NestOperationKind.Breeding) { error = "서버에 부화 작업 저장 기능이 연결되지 않았습니다."; return false; }
            var state = State();
            if (state == null || state.jobs.Any(j => j == null || j.reward == null || string.IsNullOrEmpty(j.id))) return false;
            if (r == null || r.automatic || r.maxAttempts != 1) return false;
            if (state.jobs.Any(j => j.kind == r.kind.ToString() && (r.kind != NestOperationKind.Hatching || j.slot == r.hatchSlot))) { error = "진행 중인 작업의 결과를 먼저 확인해 주세요."; return false; }
            if (r.kind == NestOperationKind.Breeding)
            {
                parents = Targets(r);
                if (parents == null || parents[0].grade != parents[1].grade) { error = "같은 등급의 사용 가능한 드래곤 두 마리가 필요합니다."; return false; }
                int rank = Array.IndexOf(LocalForgeTransactions.Grades, parents[0].grade);
                if (rank < 0 || rank >= 4) { error = "S등급 드래곤은 교배할 수 없습니다."; return false; }
                cost = breedingGold[rank];
                foreach (var parent in parents)
                    if (!long.TryParse(parent.investedGold ?? "0", out long invested) || invested < 0) return false;
            }
            else if (r.kind == NestOperationKind.Hatching)
            {
                if (r.hatchSlot < 0 || r.hatchSlot >= state.unlockedHatchSlots) { error = "해금된 부화 슬롯을 선택하세요."; return false; }
                int rank = Array.IndexOf(LocalForgeTransactions.Grades, r.eggGrade);
                if (rank < 0 || r.eggQuantity != 1 || !(S.Data.Resources?.eggs ?? Array.Empty<DragonBreederResourceStack>()).Any(e => e != null && e.grade == r.eggGrade && e.quantity > 0)) return false;
                if (!NestHatchingRules.TryGet(r.eggGrade, out int gold, out seconds)) return false;
                cost = gold;
            }
            else return false;
            error = null; return true;
        }
        private void PreviewTimed(NestOperationRequest r, Action<NestOperationPreview> complete)
        {
            if (!TimedInputs(r, out var parents, out long cost, out int seconds, out string error))
            {
                var unavailable = new NestOperationPreview { details = error };
                if (r?.kind == NestOperationKind.Hatching && NestHatchingRules.TryGet(r.eggGrade, out int gold, out int duration)) {
                    unavailable.hasGoldCost = true; unavailable.goldCost = gold;
                    unavailable.details = "소요 시간 " + TimeSpan.FromSeconds(duration).ToString(@"hh\:mm\:ss") + "\n" + error;
                }
                complete(unavailable); return;
            }
            timedQuote = Guid.NewGuid().ToString("N"); timedKey = r.Key; timedFingerprint = TimedFingerprint;
            int rank = parents == null ? -1 : Array.IndexOf(LocalForgeTransactions.Grades, parents[0].grade);
            complete(new NestOperationPreview { hasGoldCost = true, goldCost = cost, canExecute = S.Data.Gold >= cost,
                hasChance = parents != null, chancePercent = rank >= 0 ? LocalForgeTransactions.Chance[rank] : 0,
                quoteId = timedQuote, maxAttempts = 1, details = parents != null ? "" : "소요 시간 " + TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss") });
        }
        private void ExecuteTimed(NestOperationRequest r, string quoteId, Action<NestOperationResult> complete)
        {
            if (S?.CanUseLocalEconomy != true || quoteId != timedQuote || r?.Key != timedKey || timedFingerprint != TimedFingerprint ||
                !TimedInputs(r, out var parents, out long cost, out int seconds, out string error) || S.Data.Gold < cost)
            { complete(new NestOperationResult { details = "작업 대상 또는 보유 정보가 변경되었습니다." }); return; }
            timedQuote = null;
            if (DragonBreederPlayerDataService.UsesServerTimedJobs && r.kind == NestOperationKind.Hatching)
            {
                string requestId = Guid.NewGuid().ToString("N");
                S.ExecuteTimedCommand("DB_StartHatching", requestId, new { requestId, slot = r.hatchSlot, grade = r.eggGrade }, result =>
                    complete(new NestOperationResult { ok = result.ok, jobStarted = result.ok,
                        details = result.ok ? "" : "알, 골드 또는 슬롯 상태를 확인해 주세요." }));
                return;
            }
            var state = State(); var changes = new List<DragonBreederDataChange>();
            var reward = new DragonBreederDragon { instanceId = "nest-" + Guid.NewGuid().ToString("N"), level = "1", investedGold = "0" };
            bool succeeded = true; long refund = 0;
            if (r.kind == NestOperationKind.Breeding)
            {
                int rank = Array.IndexOf(LocalForgeTransactions.Grades, parents[0].grade);
                succeeded = UnityEngine.Random.Range(0, 1000000) / 10000d < LocalForgeTransactions.Chance[rank];
                reward.grade = LocalForgeTransactions.Grades[rank + (succeeded ? 1 : 0)];
                reward.speciesId = DragonCodexHistory.CanonicalSpecies(parents[UnityEngine.Random.Range(0, 2)].speciesId);
                DragonSkillValues.BreedInto(reward, parents[0], parents[1], skillCaps[rank + (succeeded ? 1 : 0)]);
                decimal invested = parents.Sum(d => (decimal)long.Parse(d.investedGold ?? "0"));
                decimal rebate = Math.Floor(invested * .7m);
                if (rebate > int.MaxValue || S.Data.Gold - cost + rebate > int.MaxValue) { complete(new NestOperationResult { details = "환급 골드가 보유 한도를 초과합니다." }); return; }
                refund = (long)rebate;
                foreach (string key in r.dragonIds.Select(S.Data.FindDragonPageKey).Distinct())
                {
                    var page = S.Data.Read<DragonBreederDragonPage>(key);
                    page.items = page.items.Where(d => !r.dragonIds.Contains(d.instanceId)).ToArray();
                    changes.Add(new DragonBreederDataChange { key = key, json = JsonUtility.ToJson(page) });
                }
            }
            else
            {
                reward.speciesId = NestHatchingRules.SpeciesAt(UnityEngine.Random.Range(0, NestHatchingRules.SpeciesCount));
                reward.grade = r.eggGrade; reward.skillIds = new[] { DragonSkillText.Canonical(reward.speciesId) };
                var resources = S.Data.Resources;
                resources.eggs.First(e => e.grade == r.eggGrade && e.quantity > 0).quantity--;
                changes.Add(new DragonBreederDataChange { key = DragonBreederDataKeys.Resources, json = JsonUtility.ToJson(resources) });
            }
            bool immediate = r.kind == NestOperationKind.Breeding;
            if (immediate) AddReward(changes, reward);
            else {
                state.jobs = state.jobs.Concat(new[] { new DragonBreederNestJob { id = Guid.NewGuid().ToString("N"), slot = r.hatchSlot, kind = r.kind.ToString(), completedAtUtc = Now + seconds, succeeded = succeeded, reward = reward } }).ToArray();
                changes.Add(new DragonBreederDataChange { key = DragonBreederDataKeys.Nest, json = JsonUtility.ToJson(state) });
            }
            bool ok = S.ApplyLocalChanges(changes.ToArray(), refund - cost);
            complete(new NestOperationResult { ok = ok, jobStarted = ok && !immediate, hasOutcome = ok && immediate,
                succeeded = ok && succeeded, dragonId = ok && immediate ? reward.instanceId : null,
                details = ok ? "" : "작업을 처리하지 못했습니다." });
        }
        public override void Claim(string jobId, Action<NestOperationResult> complete)
        {
            if (S?.CanUseLocalEconomy != true || !JobsSupported) { complete(new NestOperationResult { details = "작업 결과를 확인할 준비가 되지 않았습니다. 잠시 후 다시 시도해 주세요." }); return; }
            if (DragonBreederPlayerDataService.UsesServerTimedJobs)
            {
                string requestId = Guid.NewGuid().ToString("N");
                S.ExecuteTimedCommand("DB_ClaimNestJob", requestId, new { requestId, jobId }, result =>
                    complete(new NestOperationResult { ok = result.ok, hasOutcome = result.ok, succeeded = result.nestSucceeded,
                        dragonId = result.dragonId, details = result.ok ? "" : "수령 가능한 작업이 아닙니다." }));
                return;
            }
            var state = State(); var job = state?.jobs?.FirstOrDefault(j => j.id == jobId);
            if (job?.reward == null || (job.kind != NestOperationKind.Breeding.ToString() && job.completedAtUtc > Now) || S.Data.FindDragon(job.reward.instanceId) != null)
            { complete(new NestOperationResult { details = "수령 가능한 작업이 아닙니다." }); return; }
            var changes = new List<DragonBreederDataChange>();
            state.jobs = state.jobs.Where(j => j.id != jobId).ToArray();
            changes.Add(new DragonBreederDataChange { key = DragonBreederDataKeys.Nest, json = JsonUtility.ToJson(state) });
            AddReward(changes, job.reward);
            bool ok = S.ApplyLocalChanges(changes.ToArray(), 0);
            complete(new NestOperationResult { ok = ok, hasOutcome = ok, succeeded = ok && job.succeeded, dragonId = ok ? job.reward.instanceId : null,
                details = ok ? "" : "작업 결과를 저장하지 못했습니다." });
        }

        private void AddReward(List<DragonBreederDataChange> changes, DragonBreederDragon reward)
        {
            reward.speciesId = DragonCodexHistory.CanonicalSpecies(reward.speciesId);
            string pageKey = S.Data.DocumentSnapshot().Keys.Where(k => k.StartsWith(DragonBreederDataKeys.DragonsPrefix)).OrderBy(k => k).FirstOrDefault() ?? DragonBreederDataKeys.DragonsPrefix + "000";
            var pending = changes.FirstOrDefault(c => c.key == pageKey);
            var page = pending != null ? JsonUtility.FromJson<DragonBreederDragonPage>(pending.json) : S.Data.Read<DragonBreederDragonPage>(pageKey);
            if (page == null) page = new DragonBreederDragonPage { schemaVersion = 1, items = Array.Empty<DragonBreederDragon>() };
            page.items = (page.items ?? Array.Empty<DragonBreederDragon>()).Concat(new[] { reward }).ToArray();
            changes.RemoveAll(c => c.key == pageKey);
            changes.Add(new DragonBreederDataChange { key = pageKey, json = JsonUtility.ToJson(page) });
            var progress = S.Data.Progress;
            if (progress != null) {
                progress.codex = (progress.codex ?? Array.Empty<string>()).Concat(new[] { reward.speciesId + "_baby" }).Distinct().ToArray();
                changes.Add(new DragonBreederDataChange { key = DragonBreederDataKeys.Progress, json = JsonUtility.ToJson(progress) });
            }
        }
    }
}
