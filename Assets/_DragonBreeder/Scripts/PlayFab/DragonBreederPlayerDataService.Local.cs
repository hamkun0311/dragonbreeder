using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private readonly LocalChangeTracker localChanges = new LocalChangeTracker();
        private readonly Dictionary<string, string> localBefore = new Dictionary<string, string>();
        private int localBaseGold;
        private object pendingLocalSave;
        private long pendingLocalRevision;
        private Dictionary<string, string> pendingLocalDocuments;
        private int pendingLocalGold;
        private bool localSaveSending, localRulesLoading, localRulesReady;
        private bool localFlushRequested;
        private DragonBreederCommandResult rejectedLocalSave;
        private DragonBreeder.Lobby.MenuUiKey? requestedLocalSyncMenu;
        public event Action<DragonBreeder.Lobby.MenuUiKey?> LocalSyncStarted;
        public event Action LocalSyncResponded;
        private JObject localMaster;
        private float localRulesRetry;
        private string localRulesError;
        public bool HasUnsyncedLocalChanges => localChanges.IsDirty;
        public bool CanUseLocalEconomy => IsReady && ShopCheckpointReady && localRulesReady && !commandInFlight && shopCommandsPending == 0;
        public bool SupportsLocalLottery => (bool?)localMaster?["localCapabilities"]?["lottery"] == true;
        public JObject LocalMaster => localMaster == null ? null : (JObject)localMaster.DeepClone();
        public string LocalEconomyStatus => !IsReady ? "계정 데이터를 불러오고 있습니다." : !ShopCheckpointReady ? "상점 저장을 복구하고 있습니다. 상태 확인 후 다시 이용해 주세요." : commandInFlight ? "이전 작업을 처리하고 있습니다." :
            !localRulesReady ? localRulesError ?? "게임 규칙을 불러오고 있습니다." :
            rejectedLocalSave != null && localChanges.IsDirty ? LocalSaveRejected().message : "";

        public bool ApplyLocalChanges(DragonBreederDataChange[] changes, long goldDelta)
        {
            long gold = Data.Gold + goldDelta;
            if (!CanUseLocalEconomy || changes == null || changes.Length == 0 || gold < 0 || gold > int.MaxValue || changes.Any(c => c == null || string.IsNullOrEmpty(c.key) || c.json == null)) return false;
            try { changes = InventoryPagePlanner.Plan(Data.DocumentSnapshot(), PreserveCodexDiscoveries(changes)).Select(p => new DragonBreederDataChange { key = p.Key, json = p.Value }).ToArray(); }
            catch (Exception e) { Debug.LogWarning("Local inventory change rejected: " + e.Message); return false; }
            if (changes.Length == 0 && goldDelta == 0) return true;
            if (!localChanges.IsDirty) localBaseGold = Data.Gold;
            foreach (var change in changes) if (!localBefore.ContainsKey(change.key)) localBefore[change.key] = Data.DocumentJson(change.key);
            ApplyCurrencyResult(new DragonBreederCommandResult { ok = true, changes = changes, balances = new[] { new DragonBreederBalanceChange { code = "GD", value = (int)gold } } }, DragonBreeder.Lobby.CurrencyFlow.Current);
            localChanges.Changed(Time.unscaledTimeAsDouble); DataChanged?.Invoke(); return true;
        }

        private void UpdateLocalSync()
        {
            if (!IsReady) return;
            if (!RestoreShopCheckpoint()) return;
            var nestController = UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.NestScreenController>();
            if (nestController != null && nestController.GetComponent<DragonBreeder.Lobby.LocalNestOperations>() == null && !nestController.GetComponents<DragonBreeder.Lobby.NestOperations>().Any(p => !(p is DragonBreeder.Lobby.PlayFabNestOperations))) nestController.gameObject.AddComponent<DragonBreeder.Lobby.LocalNestOperations>();
            var researchController = UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ResearchScreenController>();
            if (researchController != null && researchController.GetComponent<DragonBreeder.Lobby.ResearchOperations>() == null) researchController.gameObject.AddComponent<DragonBreeder.Lobby.LocalResearchOperations>();
            var questController = UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.QuestScreenController>();
            if (questController != null && questController.GetComponent<DragonBreeder.Lobby.QuestOperations>() == null) questController.gameObject.AddComponent<DragonBreeder.Lobby.LocalQuestOperations>();
            foreach (var panel in UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.ForgeEnchantPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (panel.operations == null) panel.operations = panel.gameObject.AddComponent<DragonBreeder.Lobby.LocalEnchantOperations>();
            foreach (var panel in UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.ForgeUpgradePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (panel.operations == null) panel.operations = panel.gameObject.AddComponent<DragonBreeder.Lobby.LocalUpgradeOperations>();
            if (!localRulesReady && !localRulesLoading && Time.unscaledTime >= localRulesRetry)
            {
                localRulesLoading = true;
                Send("DB_LocalStateRules", new {}, r => {
                    localRulesLoading = false; localRulesRetry = Time.unscaledTime + 10;
                    // Older deployed versions use this code for missing optional master data.
                    // Fixed-price local actions do not depend on enhancement/growth prices.
                    if (r?.code == "MASTER_DATA_MISSING")
                    {
                        localMaster = new JObject { ["schemaVersion"] = 1 };
                        localRulesReady = true; localRulesError = null;
                        Debug.LogWarning("Server master data is missing. Configured-price actions remain unavailable; fixed-rule local actions are ready.");
                        DataChanged?.Invoke(); return;
                    }
                    if (r?.ok != true || string.IsNullOrEmpty(r.message))
                    { localRulesError = "게임 규칙을 불러오지 못했습니다. 잠시 후 다시 시도합니다."; Debug.LogWarning("Local rules request failed: " + r?.code); return; }
                    try {
                        var master = JObject.Parse(r.message);
                        if ((int?)master["schemaVersion"] != 1) throw new InvalidOperationException("Unsupported master schema.");
                        localMaster = master; localRulesReady = true; localRulesError = null;
                        DataChanged?.Invoke();
                    }
                    catch (Exception e) { localRulesError = "게임 규칙 형식을 확인할 수 없습니다."; Debug.LogWarning(e.Message); }
                });
            }
            RetryPendingLocalSave();
        }

        private void RetryPendingLocalSave()
        {
            // Only retry an explicitly submitted snapshot. New local changes
            // remain local until a menu/lifecycle flush or an authoritative command.
            if (pendingLocalSave != null) FlushLocalChanges(false);
        }

        public void FlushLocalChanges(bool immediately = true, bool allowCharacterDraft = false,
            DragonBreeder.Lobby.MenuUiKey? menu = null)
        {
            if (characterEditing && (Data.HasLoadoutDraft || localBefore.ContainsKey(DragonBreederDataKeys.Characters)) && !allowCharacterDraft) return;
            if (!localChanges.IsDirty && !Data.HasLoadoutDraft) return;
            if (immediately && menu.HasValue) requestedLocalSyncMenu = menu;
            if (immediately) localFlushRequested = true;
            if (!IsReady || commandInFlight || localSaveSending) return;
            StageFinalCharacterState();
            if (!localChanges.IsDirty) { localFlushRequested = false; requestedLocalSyncMenu = null; return; }
            if (!localChanges.TryBegin(Time.unscaledTimeAsDouble, immediately, out long revision)) return;
            bool firstSubmission = pendingLocalSave == null;
            if (firstSubmission)
            {
                pendingLocalRevision = revision;
                pendingCharacterSnapshot = characterSnapshotRequested;
                pendingLocalDocuments = localBefore.Keys.Where(k => localBefore[k] != ReadLocalDocument(k)).ToDictionary(k => k, ReadLocalDocument);
                if (pendingCharacterSnapshot)
                    foreach (var pair in FinalCharacterDocuments()) pendingLocalDocuments[pair.Key] = pair.Value;
                pendingLocalGold = Data.Gold;
                if (pendingLocalDocuments.Count == 0 && pendingLocalGold == localBaseGold)
                { localFlushRequested = false; requestedLocalSyncMenu = null; localChanges.Complete(revision, true, Time.unscaledTimeAsDouble); localBefore.Clear(); CompleteCharacterSaves(revision, new DragonBreederCommandResult { ok = true }); SendNext(); return; }
                pendingLocalSave = new { requestId = Guid.NewGuid().ToString("N"), expectedGold = localBaseGold,
                    gold = pendingLocalGold, characterTrainingGold = CharacterTrainingSpend(pendingLocalDocuments), documents = pendingLocalDocuments.Select(k => new {
                        key = k.Key, before = localBefore.TryGetValue(k.Key, out var before) ? before : ReadLocalDocument(k.Key), json = k.Value }).ToArray() };
            }
            // Keep an explicit newer close/menu save queued behind an older in-flight snapshot.
            localFlushRequested &= localChanges.Revision > pendingLocalRevision;
            // Retries keep the exact request ID and payload after an uncertain response.
            try { PersistSubmittedShopSnapshot(); }
            catch (Exception e) {
                localChanges.Complete(revision, false, Time.unscaledTimeAsDouble);
                CompleteShopSaves(pendingLocalRevision, false);
                Debug.LogWarning("Local snapshot submission blocked: " + e.Message); return;
            }
            localSaveSending = true;
            if (firstSubmission) {
                var sourceMenu = requestedLocalSyncMenu;
                requestedLocalSyncMenu = null;
                LocalSyncStarted?.Invoke(sourceMenu);
            }
            if (firstSubmission && pendingCharacterSnapshot) CharacterSyncStarted?.Invoke();
            Send(pendingCharacterSnapshot ? "DB_SaveCharacterState" : "DB_CommitLocalState", pendingLocalSave,
                r => CompleteLocalSave(revision, r));
        }

        private DragonBreederCommandResult LocalSaveRejected() => Fail("LOCAL_SAVE_REJECTED",
            (rejectedLocalSave?.code == "SLOT_MISMATCH" ? "캐릭터 장비의 부위와 직업을 확인한 뒤 다시 저장해 주세요." :
                "서버 저장 상태가 달라졌습니다. 변경 내용은 보관되어 있습니다.") + " [" + rejectedLocalSave?.code + "]");

        private void CompleteLocalSave(long revision, DragonBreederCommandResult r)
        {
            if (!ShopSnapshotAccountMatches) r = Fail("ACCOUNT_CHANGED");
            localSaveSending = false;
            bool ok = r?.ok == true;
            localChanges.Complete(revision, false, Time.unscaledTimeAsDouble);
            if (!ok) {
                // SLOT_MISMATCH is rejected before any write/debit by both local-save handlers.
                // Do not acknowledge or discard drafts. Retire only this rejected request so
                // an explicit corrected final snapshot can be built at the next boundary.
                bool definiteConflict = UsesServerTimedJobs && (r?.code == "LOCAL_STATE_CONFLICT" || r?.code == "LOCAL_CURRENCY_CONFLICT" ||
                    r?.code == "SERVER_MANAGED_TIMED_STATE");
                bool rejected = (r?.code == "SLOT_MISMATCH" || definiteConflict) && !r.reloadRequired &&
                    (r.changes == null || r.changes.Length == 0) && (r.balances == null || r.balances.Length == 0);
                if (rejected) {
                    // A deterministic invalid loadout cannot succeed by replaying it.
                    // Release the UI so the player can correct the retained draft.
                    LocalSyncResponded?.Invoke();
                    if (pendingCharacterSnapshot) CharacterSyncResponded?.Invoke();
                    rejectedLocalSave = r;
                    pendingLocalSave = null;
                    pendingLocalDocuments = null;
                    localFlushRequested = false;
                    requestedLocalSyncMenu = null;
                }
                if (rejected) {
                    CompleteCharacterSaves(pendingLocalRevision, r);
                    CompleteShopSaves(pendingLocalRevision, false);
                    // None of these commands has reached the server. Complete their callers
                    // explicitly so currency locks/processing flags do not remain held forever.
                    var waiting = commands.ToArray();
                    commands.Clear();
                    foreach (var command in waiting) {
                        try { command.Complete?.Invoke(LocalSaveRejected()); }
                        catch (Exception exception) { Debug.LogException(exception); }
                    }
                    DataChanged?.Invoke();
                }
                Debug.LogWarning((rejected ? "Local save rejected; draft retained: " : "Local save pending: ") + r?.code);
                return;
            }
            LocalSyncResponded?.Invoke();
            if (pendingCharacterSnapshot) CharacterSyncResponded?.Invoke();
            rejectedLocalSave = null;
            // Acknowledge only the generation actually sent, even after a retry.
            AcknowledgeLocalSnapshot(pendingLocalRevision);
            foreach (var pair in pendingLocalDocuments)
            { if (ReadLocalDocument(pair.Key) == pair.Value) localBefore.Remove(pair.Key); else localBefore[pair.Key] = pair.Value; }
            localBaseGold = pendingLocalGold;
            pendingLocalSave = null;
            characterSnapshotRequested = localBefore.ContainsKey(DragonBreederDataKeys.Profile) || localBefore.ContainsKey(DragonBreederDataKeys.Loadout) || localBefore.ContainsKey(DragonBreederDataKeys.Characters);
            ClearShopCheckpoint();
            FinishShopCheckpointRecovery();
            CompleteCharacterSaves(pendingLocalRevision, r);
            CompleteShopSaves(pendingLocalRevision, true);
            if (!localChanges.IsDirty) localBefore.Clear();
            SendNext();
        }

        private void AcknowledgeLocalSnapshot(long revision) => localChanges.Acknowledge(revision);
        private string ReadLocalDocument(string key) => Data.DocumentJson(key);

        private void ExecuteLocalEnhancement(string pageKey, string id, int maximum, Action<DragonBreederCommandResult> done)
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled)
            {
                string requestId = Guid.NewGuid().ToString("N");
                Enqueue("DB_EnhanceEquipmentChunk", requestId, new { requestId, pageKey, instanceId = id, maxAttempts = maximum }, done);
                return;
            }
#endif
            if (!CanUseLocalEconomy || maximum < 1 || maximum > 500)
            { done?.Invoke(Fail("LOCAL_RULES_NOT_READY")); return; }
            var page = Data.Read<DragonBreederEquipmentPage>(pageKey);
            var item = page?.items?.FirstOrDefault(x => x.instanceId == id);
            var resources = Data.Resources; var progress = Data.Progress;
            if (item == null || item.locked || resources?.minerals == null || progress?.pity == null || item.options == null)
            { done?.Invoke(Fail("INVALID_EQUIPMENT")); return; }
            if (!EquipmentEnhancementPrices.TryGet(item.grade, out int baseCost, out int perLevel))
            { done?.Invoke(Fail("LOCAL_ENHANCEMENT_PRICE_MISSING")); return; }
            var pity = progress.pity.FirstOrDefault(p => p.system == "enhance" && p.grade == item.grade);
            if (pity == null) { pity = new DragonBreederPity { system = "enhance", grade = item.grade }; progress.pity = progress.pity.Concat(new[] { pity }).ToArray(); }
            int gold = Data.Gold; var rows = new List<BatchAttemptResult>(); int successes = 0;
            for (int n = 0; n < maximum; n++)
            {
                if (!int.TryParse(item.enhancementLevel, out int level) || !LocalEnhancementRules.TryQuote(item.grade, level, pity.failures, baseCost, perLevel, out int chance, out long cost)) break;
                var values = new List<int>();
                foreach (var option in item.options) { if (!int.TryParse(option.value, out int value)) { done?.Invoke(Fail("INVALID_OPTION")); return; } values.Add(value); }
                var increased = new List<int>();
                foreach (int value in values) { if (!LocalEnhancementRules.TryIncreaseOption(item.grade, value, out int next)) { done?.Invoke(Fail("OPTION_OUT_OF_RANGE")); return; } increased.Add(next); }
                if (values.Count > 0 && values.SequenceEqual(increased)) break;
                var mineral = resources.minerals.FirstOrDefault(m => m.grade == item.grade && m.quantity > 0);
                if (mineral == null || cost > gold) break;
                bool success = UnityEngine.Random.Range(0, 1000000) / 10000d < chance;
                gold -= (int)cost; mineral.quantity--;
                if (success) { successes++; pity.failures = 0; item.enhancementLevel = (level + 1).ToString(); for (int j = 0; j < increased.Count; j++) item.options[j].value = increased[j].ToString(); }
                else pity.failures = Math.Min(100, pity.failures + 1);
                rows.Add(new BatchAttemptResult { attempt = rows.Count + 1, beforeLevel = level, afterLevel = success ? level + 1 : level, succeeded = success, goldSpent = cost, materialSpent = 1 });
            }
            if (rows.Count == 0) { done?.Invoke(Fail("NO_ATTEMPTS")); return; }
            var changes = new[] { new DragonBreederDataChange { key = pageKey, json = JsonUtility.ToJson(page) },
                new DragonBreederDataChange { key = DragonBreederDataKeys.Resources, json = JsonUtility.ToJson(resources) },
                new DragonBreederDataChange { key = DragonBreederDataKeys.Progress, json = JsonUtility.ToJson(progress) } };
            var result = new DragonBreederCommandResult { ok = true, attempted = rows.Count, succeeded = successes, stoppedBy = "LOCAL_BATCH", attemptResults = rows.ToArray(), changes = changes, balances = new[] { new DragonBreederBalanceChange { code = "GD", value = gold } } };
            if (!ApplyLocalChanges(changes, (long)gold - Data.Gold)) { done?.Invoke(Fail("LOCAL_INVENTORY_REJECTED")); return; }
            done?.Invoke(result);
        }

        private void OnApplicationPause(bool paused) { if (paused) FlushLocalChanges(true, true); }
        private void OnApplicationQuit() => FlushLocalChanges(true, true);
    }
}
