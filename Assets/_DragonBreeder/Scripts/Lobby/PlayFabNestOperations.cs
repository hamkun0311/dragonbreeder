using System;
using System.Collections.Generic;
using DragonBreeder.Backend;

namespace DragonBreeder.Lobby
{
    // Runtime fallback for growth only. Other nest actions require their own provider.
    public sealed class PlayFabNestOperations : NestOperations
    {
        private DragonBreederPlayerDataService service;
        private int revision;
        private string cachedId;
        private string stateKey;
        private DragonBreederCommandResult cached;
        private readonly Dictionary<string, (string id, int level, int revision, int maximum, string ruleKey)> quotes =
            new Dictionary<string, (string, int, int, int, string)>();
        private readonly Dictionary<string, List<Action<DragonBreederCommandResult>>> waiting =
            new Dictionary<string, List<Action<DragonBreederCommandResult>>>();

        private void OnEnable()
        {
            service = DragonBreederPlayerDataService.Instance;
        }
        private void OnDisable()
        {
            service = null;
            Invalidate();
        }
        private void Invalidate() { revision++; cached = null; cachedId = null; quotes.Clear(); }

        private void SynchronizeVersion(string id)
        {
            var data = service.Data;
            string key = data.PlayFabId + ":" + data.Gold + ":" + id + ":" +
                UnityEngine.JsonUtility.ToJson(data.FindDragon(id)) + ":" + UnityEngine.JsonUtility.ToJson(data.Resources) + ":" +
                UnityEngine.JsonUtility.ToJson(data.Loadout) + ":" + UnityEngine.JsonUtility.ToJson(data.Quest);
            var dragon = data.FindDragon(id);
            DragonGrowthCost.TryGetBaseGold(dragon?.grade, out int basis);
            key += ":" + DragonGrowthCost.FormulaVersion + ":" + basis;
            if (key == stateKey) return;
            Invalidate(); stateKey = key;
        }

        public override void Preview(NestOperationRequest request, Action<NestOperationPreview> complete)
        {
            if (request?.kind != NestOperationKind.Growth || request.dragonIds?.Length != 1 || service?.IsReady != true)
            { complete(new NestOperationPreview { details = "서버 기능 준비 중입니다." }); return; }
            string id = request.dragonIds[0];
            SynchronizeVersion(id);
            Action<DragonBreederCommandResult> present = result =>
            {
                var plan = result?.growthPlan;
                string token = Guid.NewGuid().ToString("N");
                if (result?.ok == true && plan != null)
                {
                    if (quotes.Count > 64) quotes.Clear();
                    quotes[token] = (id, plan.startLevel, revision, request.automatic ? plan.maxAttempts : Math.Min(1, plan.maxAttempts), plan.ruleKey);
                }
                complete(new NestOperationPreview
                {
                    canExecute = result?.ok == true && plan?.maxAttempts > 0,
                    hasGoldCost = result?.ok == true && plan != null,
                    goldCost = plan?.goldCost ?? 0, maxAttempts = plan?.maxAttempts ?? 0,
                    totalGoldCost = plan?.totalGoldCost ?? 0, quoteId = token,
                    details = plan == null ? "성장 비용·상한 설정을 확인할 수 없습니다." :
                        "레벨 상한 " + (plan.maxLevel < 0 ? "없음" : plan.maxLevel.ToString()),
                    consumption = plan?.materialPerAttempt > 0 ?
                        plan.materialGrade + "등급 재료 " + plan.materialPerAttempt + "개 / 회" : ""
                });
            };
            if (cached != null && cachedId == id) { present(cached); return; }
            string loadingKey = revision + ":" + id;
            if (waiting.TryGetValue(loadingKey, out var callbacks)) { callbacks.Add(present); return; }
            callbacks = new List<Action<DragonBreederCommandResult>> { present };
            waiting.Add(loadingKey, callbacks);
            int tokenRevision = revision;
            service.PreviewDragonGrowth(service.Data.FindDragonPageKey(id), id, result =>
            {
                if (this == null) return;
                waiting.Remove(loadingKey);
                if (tokenRevision == revision) { cachedId = id; cached = result; }
                foreach (var callback in callbacks) callback(tokenRevision == revision ? result : null);
            });
        }

        public override void Execute(NestOperationRequest request, string quoteId, Action<NestOperationResult> complete)
        {
            if (request?.dragonIds?.Length == 1 && service?.IsReady == true) SynchronizeVersion(request.dragonIds[0]);
            if (request?.kind != NestOperationKind.Growth || request.dragonIds?.Length != 1 ||
                service?.IsReady != true || !quotes.TryGetValue(quoteId ?? "", out var quote) ||
                quote.revision != revision || quote.id != request.dragonIds[0] ||
                request.maxAttempts < 1 || request.maxAttempts > quote.maximum ||
                (!request.automatic && request.maxAttempts != 1))
            { complete(new NestOperationResult { details = "성장 정보가 변경되었습니다. 다시 확인해 주세요." }); return; }
            quotes.Remove(quoteId);
            service.GrowDragon(service.Data.FindDragonPageKey(quote.id), quote.id, quote.level, quote.ruleKey, request.maxAttempts, result =>
                complete(new NestOperationResult { ok = result?.ok == true, hasOutcome = result?.ok == true && result.attempted > 0,
                    succeeded = result?.ok == true && result.attempted > 0,
                    title = request.automatic ? "연속 성장 결과" : "성장 결과",
                    details = result?.ok == true ? "" : result?.message ?? "성장 결과를 확인할 수 없습니다.",
                    attempted = result?.attempted ?? 0, attemptResults = result?.attemptResults, stoppedBy = result?.stoppedBy }));
        }
    }
}
