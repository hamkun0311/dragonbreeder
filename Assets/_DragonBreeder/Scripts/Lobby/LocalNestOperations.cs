using System;
using System.Linq;
using System.Collections.Generic;
using DragonBreeder.Backend;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public sealed partial class LocalNestOperations : NestOperations
    {
        private DragonBreederPlayerDataService S => DragonBreederPlayerDataService.Instance;
        private PlayFabNestOperations Growth => GetComponent<PlayFabNestOperations>() ?? gameObject.AddComponent<PlayFabNestOperations>();
        private string token, key, fingerprint;
        private readonly int[] fusionCosts = { 0, 20, 60, 150, 400 };
        private readonly int[] skillCaps = { 2, 4, 6, 8, 11 };
        private string Fingerprint => S.Data.Gold + ":" + string.Join("|", S.Data.DragonItems().Select(d => JsonUtility.ToJson(d))) + S.Data.DocumentJson(DragonBreederDataKeys.Progress);
        private DragonBreederDragon[] Targets(NestOperationRequest r)
        {
            if (S?.CanUseLocalEconomy != true || r?.dragonIds?.Length != 2 || r.dragonIds.Distinct().Count() != 2) return null;
            var ds = r.dragonIds.Select(S.Data.FindDragon).ToArray();
            if (ds.Any(d => d == null || d.locked || DragonUsage.InLoadout(d.instanceId) || DragonUsage.InQuest(d.instanceId))) return null;
            int a = Array.IndexOf(LocalForgeTransactions.Grades, ds[0].grade), b = Array.IndexOf(LocalForgeTransactions.Grades, ds[1].grade);
            return a >= 0 && b == a ? ds : null;
        }
        public override void Preview(NestOperationRequest r, Action<NestOperationPreview> complete)
        {
            if (r?.kind == NestOperationKind.Growth) { Growth.Preview(r, complete); return; }
            if (r?.kind != NestOperationKind.Fusion) { PreviewTimed(r, complete); return; }
            var ds = Targets(r); if (ds == null) { complete(new NestOperationPreview { details = "같은 등급의 사용 가능한 드래곤 두 마리가 필요합니다." }); return; }
            int rank = Array.IndexOf(LocalForgeTransactions.Grades, ds[0].grade);
            long cost = fusionCosts[rank];
            int materialRank = Array.IndexOf(LocalForgeTransactions.Grades, ds[1].grade);
            int failures = S.Data.Progress?.pity?.FirstOrDefault(p => p.system == "fusion" && p.grade == ds[1].grade)?.failures ?? 0;
            token = Guid.NewGuid().ToString("N"); key = r.Key; fingerprint = Fingerprint;
            complete(new NestOperationPreview { canExecute = !r.automatic && S.Data.Gold >= cost, hasGoldCost = true, goldCost = cost, totalGoldCost = cost, maxAttempts = 1, hasChance = true, chancePercent = Math.Min(100, LocalForgeTransactions.Chance[materialRank] + failures), quoteId = token, risk = "실패하면 주 드래곤과 보조 드래곤이 모두 소멸합니다." });
        }
        public override void Execute(NestOperationRequest r, string quoteId, Action<NestOperationResult> complete)
        {
            if (r?.kind == NestOperationKind.Growth) { Growth.Execute(r, quoteId, complete); return; }
            if (r?.kind == NestOperationKind.Breeding || r?.kind == NestOperationKind.Hatching) { ExecuteTimed(r, quoteId, complete); return; }
            if (r?.kind != NestOperationKind.Fusion || quoteId != token || r.Key != key || Fingerprint != fingerprint || r.automatic) { complete(new NestOperationResult { details = "대상 정보를 다시 확인해 주세요." }); return; }
            token = null; var ds = Targets(r); if (ds == null) { complete(new NestOperationResult { details = "대상이 변경되었습니다." }); return; }
            var progress = S.Data.Progress;
            if (progress?.pity == null) { complete(new NestOperationResult { details = "성장 기록이 없습니다." }); return; }
            int rank = Array.IndexOf(LocalForgeTransactions.Grades, ds[0].grade), materialRank = Array.IndexOf(LocalForgeTransactions.Grades, ds[1].grade);
            var pity = progress.pity.FirstOrDefault(p => p.system == "fusion" && p.grade == ds[1].grade);
            if (pity == null) { pity = new DragonBreederPity { system = "fusion", grade = ds[1].grade }; progress.pity = progress.pity.Concat(new[] { pity }).ToArray(); }
            bool success = UnityEngine.Random.Range(0, 1000000) / 10000d < Math.Min(100, LocalForgeTransactions.Chance[materialRank] + pity.failures);
            pity.failures = success ? 0 : Math.Min(100, pity.failures + 1);
            if (success) {
                DragonSkillValues.FuseInto(ds[0], ds[1], skillCaps[rank]);
            }
            var removed = success ? new[] { ds[1].instanceId } : r.dragonIds;
            var keys = r.dragonIds.Select(S.Data.FindDragonPageKey).Distinct(); var changes = new List<DragonBreederDataChange>();
            foreach (var pageKey in keys) {
                var page = S.Data.Read<DragonBreederDragonPage>(pageKey);
                page.items = page.items.Where(d => !removed.Contains(d.instanceId)).Select(d => d.instanceId == ds[0].instanceId ? ds[0] : d).ToArray();
                changes.Add(new DragonBreederDataChange { key = pageKey, json = JsonUtility.ToJson(page) });
            }
            changes.Add(new DragonBreederDataChange { key = DragonBreederDataKeys.Progress, json = JsonUtility.ToJson(progress) });
            bool ok = S.ApplyLocalChanges(changes.ToArray(), -fusionCosts[rank]);
            complete(new NestOperationResult { ok = ok, hasOutcome = ok, succeeded = ok && success, title = ok ? success ? "성공" : "실패" : "결과 확인", details = ok ? success ? "스킬 융합을 완료했습니다." : "두 드래곤이 소멸했습니다." : "재화 또는 데이터가 변경되었습니다." });
        }
    }
}
