using System;
using System.Linq;
using UnityEngine;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private bool codexRewardsQueued;
        private float nextCodexRewardCheck;
        private string codexRewardRequestId, codexRewardAccount;
        public event Action<int> CodexRewardGranted;

        private void UpdateCodexRewards()
        {
            if (!IsReady || !Data.HasProfileDocument || codexRewardsQueued || Time.unscaledTime < nextCodexRewardCheck) return;
            // Older live revisions have no reward endpoint. Wait for a supporting
            // rules response instead of repeatedly disrupting login/recovery.
            var supported = localMaster?["localCapabilities"]?["codexAdultRewards"];
            if (supported?.Type != Newtonsoft.Json.Linq.JTokenType.Boolean || !(bool)supported) return;
            if (codexRewardAccount != Data.PlayFabId) { codexRewardAccount = Data.PlayFabId; codexRewardRequestId = null; }
            var paid = Data.CodexRewards?.paidAdultForms ?? Array.Empty<string>();
            // Only actual inventory and persisted gameplay records trigger the
            // server check. DiscoveredDragonForms also includes a display cache.
            bool pending = (Data.Progress?.codex ?? Array.Empty<string>()).Select(DragonCodexHistory.NormalizeRecord)
                .Concat(Data.DragonItems().Select(DragonCodexHistory.FormId))
                .Any(id => id != null && int.TryParse(id.Substring(4), out int number) && number % 3 == 0 && !paid.Contains(id));
            if (!pending) return;
            codexRewardsQueued = true;
            if (codexRewardRequestId == null) codexRewardRequestId = Guid.NewGuid().ToString("N");
            string requestId = codexRewardRequestId;
            // Enqueue flushes local changes first, so the server sees the newly
            // discovered form before deciding and journals the RB grant itself.
            Enqueue("DB_ReconcileCodexRewards", requestId, new { requestId }, result => {
                codexRewardsQueued = false; nextCodexRewardCheck = Time.unscaledTime + 10;
                if (result?.ok != true) return; // uncertain retries retain the same ID
                codexRewardRequestId = null;
                if (result.codexRewardRuby > 0) CodexRewardGranted?.Invoke(result.codexRewardRuby);
            });
        }

        private DragonBreederDataChange[] PreserveCodexDiscoveries(DragonBreederDataChange[] changes)
        {
            var dragonChanges = changes.Where(c => c.key.StartsWith(DragonBreederDataKeys.DragonsPrefix, StringComparison.Ordinal)).ToArray();
            if (dragonChanges.Length == 0) return changes;
            var progressChange = changes.FirstOrDefault(c => c.key == DragonBreederDataKeys.Progress);
            var progress = progressChange == null ? Data.Progress : JsonUtility.FromJson<DragonBreederProgress>(progressChange.json);
            if (progress == null) return changes;
            var before = progress.codex ?? Array.Empty<string>();
            var records = before.Concat(dragonChanges.SelectMany(c => JsonUtility.FromJson<DragonBreederDragonPage>(c.json)?.items ?? Array.Empty<DragonBreederDragon>())
                .Select(DragonCodexHistory.FormId).Where(id => id != null)).Distinct().ToArray();
            if (records.Length == before.Length) return changes;
            progress.codex = records;
            return changes.Where(c => c.key != DragonBreederDataKeys.Progress).Concat(new[] {
                new DragonBreederDataChange { key = DragonBreederDataKeys.Progress, json = JsonUtility.ToJson(progress) }
            }).ToArray();
        }
    }
}
