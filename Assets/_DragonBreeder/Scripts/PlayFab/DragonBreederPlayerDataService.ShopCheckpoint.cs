using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;
using DragonBreeder.Lobby;

namespace DragonBreeder.Backend
{
    public sealed partial class DragonBreederPlayerDataService
    {
        private string shopCheckpointAccount;
        private string submittedShopIdentity;
        private bool shopCheckpointRecovering;
        private readonly List<(long revision, Action<bool> done)> shopSaveWaiters = new List<(long, Action<bool>)>();
        private string ShopCheckpointPath {
            get {
                using (var hash = SHA256.Create()) {
                    var key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(PlayFab.PlayFabSettings.staticSettings.TitleId + ":" + Data.PlayFabId))).Replace("-", "");
                    return Path.Combine(Application.persistentDataPath, "shop-local-" + key + ".json");
                }
            }
        }
        private bool ShopCheckpointReady {
            get {
#if UNITY_EDITOR
                if (DragonBreeder.Testing.OfflineUiSession.Enabled) return true;
#endif
                return !shopCheckpointRecovering && shopCheckpointAccount == PlayFab.PlayFabSettings.staticSettings.TitleId + ":" + Data.PlayFabId &&
                    Data.PlayFabId == PlayFabLoginService.PlayerId;
            }
        }
        public bool CanChangeLocalShop => CanUseLocalEconomy && pendingLocalSave == null && !localSaveSending && !Data.HasLoadoutDraft;

        private void WriteShopCheckpoint(object payload, bool character)
        {
            var json = ShopLocalCheckpointStore.Encode(Data.PlayFabId, PlayFab.PlayFabSettings.staticSettings.TitleId, character, payload);
            ShopLocalCheckpointStore.WriteAtomic(ShopCheckpointPath, json);
        }

        // Store the complete economy snapshot before exposing a newly drawn ticket.
        // It includes earlier unsent changes so a restored wallet never loses its source data.
        public bool ApplyLocalShopChanges(DragonBreederDataChange[] changes, long delta)
        {
            if (!CanChangeLocalShop || changes == null || changes.Length == 0 || (long)Data.Gold + delta < 0 || (long)Data.Gold + delta > int.MaxValue) return false;
            var documents = localBefore.Keys.ToDictionary(k => k, ReadLocalDocument);
            foreach (var change in changes) documents[change.key] = change.json;
            var payload = new { requestId = Guid.NewGuid().ToString("N"), expectedGold = localChanges.IsDirty ? localBaseGold : Data.Gold,
                gold = (int)(Data.Gold + delta), characterTrainingGold = CharacterTrainingSpend(documents),
                documents = documents.Select(p => new { key = p.Key, before = localBefore.TryGetValue(p.Key, out var before) ? before : ReadLocalDocument(p.Key), json = p.Value }).ToArray() };
            bool character = characterSnapshotRequested || documents.ContainsKey(DragonBreederDataKeys.Profile) ||
                documents.ContainsKey(DragonBreederDataKeys.Loadout) || documents.ContainsKey(DragonBreederDataKeys.Characters);
            try { WriteShopCheckpoint(payload, character); }
            catch (Exception e) { Debug.LogWarning("Shop checkpoint failed: " + e.Message); return false; }
            if (ApplyLocalChanges(changes, delta)) return true;
            // The checkpoint remains recoverable. Do not allow another draw to overwrite it.
            shopCheckpointAccount = null;
            return false;
        }

        public bool RestoreShopCheckpoint()
        {
            if (!IsReady) return false;
            string identity = PlayFab.PlayFabSettings.staticSettings.TitleId + ":" + Data.PlayFabId;
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) { shopCheckpointAccount = identity; return true; }
#endif
            if (Data.PlayFabId != PlayFabLoginService.PlayerId) return false;
            if (shopCheckpointAccount == identity) return true;
            try {
                if (File.Exists(ShopCheckpointPath)) {
                    if (localChanges.IsDirty || pendingLocalSave != null) return false;
                    var root = ShopLocalCheckpointStore.Decode(File.ReadAllText(ShopCheckpointPath, Encoding.UTF8), Data.PlayFabId, PlayFab.PlayFabSettings.staticSettings.TitleId);
                    var payload = (JObject)root["payload"];
                    var docs = (JArray)payload["documents"];
                    pendingLocalDocuments = docs.ToDictionary(d => (string)d["key"], d => (string)d["json"]);
                    foreach (var d in docs) localBefore[(string)d["key"]] = (string)d["before"];
                    localBaseGold = (int)payload["expectedGold"]; pendingLocalGold = (int)payload["gold"];
                    ApplyCurrencyResult(new DragonBreederCommandResult { ok = true,
                        changes = pendingLocalDocuments.Select(p => new DragonBreederDataChange { key = p.Key, json = p.Value }).ToArray(),
                        balances = new[] { new DragonBreederBalanceChange { code = "GD", value = pendingLocalGold } } }, CurrencyFlow.Current);
                    localChanges.Changed(Time.unscaledTimeAsDouble); pendingLocalRevision = localChanges.Revision;
                    pendingCharacterSnapshot = (bool?)root["character"] == true;
                    pendingLocalSave = ShopLocalCheckpointStore.ToParameters(payload);
                    shopCheckpointRecovering = true;
                    // Recovery resends exactly the durable request, including when its response was lost.
                    shopCheckpointAccount = identity;
                    FlushLocalChanges(true, true, MenuUiKey.Shop);
                    DataChanged?.Invoke();
                }
                shopCheckpointAccount = identity;
                return true;
            } catch (Exception e) { Debug.LogWarning("Shop checkpoint recovery blocked: " + e.Message); return false; }
        }

        public void CommitLocalShop(Action<bool> done)
        {
            if (!IsReady) { done?.Invoke(false); return; }
            if (!localChanges.IsDirty) { done?.Invoke(true); return; }
            shopSaveWaiters.Add((localChanges.Revision, done));
            FlushLocalChanges(true, false, MenuUiKey.Shop);
        }
        private void CompleteShopSaves(long revision, bool ok)
        {
            var waiters = shopSaveWaiters.Where(w => w.revision <= revision).ToArray();
            foreach (var waiter in waiters) { shopSaveWaiters.Remove(waiter); waiter.done?.Invoke(ok); }
        }
        private void PersistSubmittedShopSnapshot()
        {
            // The PostgreSQL development client uses the same durable envelope for every submitted local save.
            if (UsesServerTimedJobs || File.Exists(ShopCheckpointPath)) {
                var identity = PlayFab.PlayFabSettings.staticSettings.TitleId + ":" + Data.PlayFabId;
                if (shopCheckpointAccount != identity || Data.PlayFabId != PlayFabLoginService.PlayerId)
                    throw new InvalidOperationException("Shop account changed; original snapshot retained.");
                submittedShopIdentity = identity;
                WriteShopCheckpoint(pendingLocalSave, pendingCharacterSnapshot);
            }
        }
        private bool ShopSnapshotAccountMatches => submittedShopIdentity == null ||
            submittedShopIdentity == PlayFab.PlayFabSettings.staticSettings.TitleId + ":" + Data.PlayFabId && Data.PlayFabId == PlayFabLoginService.PlayerId;
        private void FinishShopCheckpointRecovery()
        {
            submittedShopIdentity = null;
            if (!shopCheckpointRecovering) return;
            shopCheckpointRecovering = false;
            // A replay may already have been applied before another device advanced the account.
            // Read the current authoritative snapshot before allowing any further local action.
            recoveryComplete = false;
            LoadSnapshot();
        }
        private void ClearShopCheckpoint()
        {
            try { if (File.Exists(ShopCheckpointPath)) File.Delete(ShopCheckpointPath); }
            catch (Exception e) { Debug.LogWarning("Shop checkpoint cleanup deferred: " + e.Message); }
        }
    }
}
