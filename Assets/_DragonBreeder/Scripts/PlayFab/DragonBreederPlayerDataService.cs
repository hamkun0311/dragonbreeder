using System;
using System.Collections.Generic;
using System.Globalization;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

namespace DragonBreeder.Backend
{
    /// <summary>Loads once after login and serializes this client's server commands.</summary>
    public sealed partial class DragonBreederPlayerDataService : MonoBehaviour
    {
        private const string PendingCreateIdKey = "DragonBreeder.PendingCreate.Id";
        private const string PendingCreateClassKey = "DragonBreeder.PendingCreate.Class";
        private const string PendingCreateNicknameKey = "DragonBreeder.PendingCreate.Nickname";
        private const string PendingCreateDisplayNameKey = "DragonBreeder.PendingCreate.DisplayName";
        private const int DisplayNameAttempts = 5;
        private static readonly System.Random DisplayNameRandom = new System.Random();
        private static readonly string[] ClassIds = { "warrior", "archer", "wizard", "priest" };

        private readonly Queue<QueuedCommand> commands = new Queue<QueuedCommand>();
        private readonly DragonBreederPlayerData playerData = new DragonBreederPlayerData();
        private bool loading;
        private bool commandInFlight;
        private bool recoveryComplete;
        private bool loadoutCommitPending;
        private float nextLoadAttempt;
        private float nextRecoveryAttempt;
        private readonly CloudRequestBackoff cloudBackoff = new CloudRequestBackoff();

        public static DragonBreederPlayerDataService Instance { get; private set; }
        public DragonBreederPlayerData Data => playerData;
        public bool IsLoaded { get; private set; }
        public bool IsReady => IsLoaded && recoveryComplete;
        public bool IsLoadoutCommitPending => loadoutCommitPending;
        public event Action DataChanged;
        public event Action<string> LoadFailed;

        private sealed class QueuedCommand
        {
            public string Name;
            public string RequestId;
            public string ShopAccount;
            public string ShopTitle;
            public object Parameters;
            public Action<DragonBreederCommandResult> Complete;
            public DragonBreeder.Lobby.CurrencyFlow.Origin CurrencyOrigin;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateInstance()
        {
            if (Instance != null) return;
            var gameObject = new GameObject(nameof(DragonBreederPlayerDataService));
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<DragonBreederPlayerDataService>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) return;
#endif
            if (!PlayFabLoginService.IsLoggedIn || loading) return;
            UpdateLocalSync();
            UpdateCodexRewards();
            if (!IsLoaded && Time.unscaledTime >= nextLoadAttempt) LoadSnapshot();
            else if (IsLoaded && !recoveryComplete && !commandInFlight &&
                     Time.unscaledTime >= nextRecoveryAttempt) RecoverPreviousTransaction();
        }

        public void LoadSnapshot()
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) return;
#endif
            if (loading || commandInFlight || !PlayFabLoginService.IsLoggedIn) return;
            loading = true;
#if UNITY_EDITOR
            if (PlayFabSettings.staticSettings.TitleId == DragonBreederDevApi.Title)
            {
                StartCoroutine(DragonBreederDevApi.ReadSnapshot(snapshot =>
                {
                    loading = false;
                    if (snapshot?.ok != true || snapshot.playerId != PlayFabLoginService.PlayerId)
                    {
                        OnLoadFailure("Development API snapshot was unavailable.");
                        return;
                    }
                    playerData.Replace(snapshot.playerId, snapshot.displayName, snapshot.gold, snapshot.ruby, snapshot.Records());
                    IsLoaded = true;
                    DataChanged?.Invoke();
                    RecoverPreviousTransaction();
                }));
                return;
            }
#endif
            var request = new GetPlayerCombinedInfoRequest
            {
                InfoRequestParameters = new GetPlayerCombinedInfoRequestParams
                {
                    GetUserAccountInfo = true,
                    GetUserReadOnlyData = true,
                    GetUserVirtualCurrency = true
                }
            };
            PlayFabClientAPI.GetPlayerCombinedInfo(request, result =>
            {
                loading = false;
                GetPlayerCombinedInfoResultPayload info = result.InfoResultPayload;
                if (info == null)
                {
                    OnLoadFailure("Player info was missing from the response.");
                    return;
                }
                string displayName = info.AccountInfo?.TitleInfo?.DisplayName;
                int gold = Balance(info.UserVirtualCurrency, "GD");
                int ruby = Balance(info.UserVirtualCurrency, "RB");
                playerData.Replace(result.PlayFabId, displayName, gold, ruby, info.UserReadOnlyData);
                IsLoaded = true;
                DataChanged?.Invoke();
                RecoverPreviousTransaction();
            }, error =>
            {
                loading = false;
                OnLoadFailure(error.GenerateErrorReport());
            });
        }

        private static int Balance(Dictionary<string, int> balances, string code)
        {
            return balances != null && balances.TryGetValue(code, out int value) ? value : 0;
        }

        private void OnLoadFailure(string message)
        {
            nextLoadAttempt = Time.unscaledTime + 5f;
            Debug.LogWarning($"DragonBreeder PlayerData load failed: {message}", this);
            LoadFailed?.Invoke(message);
        }

        private void RecoverPreviousTransaction()
        {
            if (recoveryComplete) return;
            commandInFlight = true;
            Send("DB_RecoverPending", new { }, result =>
            {
                commandInFlight = false;
                if (result != null && result.ok)
                {
                    playerData.Apply(result);
                    recoveryComplete = true;
                    DataChanged?.Invoke();
                    SendNext();
                }
                else if (result != null && result.code == "NO_PENDING_TRANSACTION")
                {
                    recoveryComplete = true;
                    DataChanged?.Invoke();
                    SendNext();
                }
                else
                {
                    nextRecoveryAttempt = Time.unscaledTime + 10f;
                    Debug.LogWarning($"Player transaction needs recovery: {result?.code}", this);
                }
            });
        }

        public void CreateProfile(int classIndex, string nickname, Action<DragonBreederCommandResult> complete)
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled) { complete?.Invoke(Fail("OFFLINE_TEST_PROFILE")); return; }
#endif
            if (!IsLoaded || classIndex < 0 || classIndex >= ClassIds.Length || string.IsNullOrWhiteSpace(nickname) ||
                nickname.Contains("#"))
            {
                complete?.Invoke(Fail("INVALID_PROFILE_REQUEST"));
                return;
            }
            if (playerData.HasProfileDocument)
            {
                complete?.Invoke(Fail("PROFILE_EXISTS"));
                return;
            }
            string classId = ClassIds[classIndex];
            string requested = nickname.Trim();
#if UNITY_EDITOR
            if (PlayFabSettings.staticSettings.TitleId == DragonBreederDevApi.Title)
            {
                string devRequestId = Guid.NewGuid().ToString("N");
                string displayName = CreateDisplayName(requested);
                Enqueue("DB_CreateProfile", devRequestId, new { requestId = devRequestId, classId, nickname = displayName }, result =>
                {
                    if (result.ok && !string.IsNullOrEmpty(result.displayName)) playerData.SetDisplayName(result.displayName);
                    complete?.Invoke(result);
                });
                return;
            }
#endif
            string requestId = ExistingCreateId(classId, requested);
            if (string.IsNullOrEmpty(requestId))
            {
                requestId = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(PendingCreateIdKey, requestId);
                PlayerPrefs.SetString(PendingCreateClassKey, classId);
                PlayerPrefs.SetString(PendingCreateNicknameKey, requested);
                PlayerPrefs.DeleteKey(PendingCreateDisplayNameKey);
                PlayerPrefs.Save();
            }
            if (HasNicknameTag(playerData.DisplayName, requested))
            {
                QueueCreate(requestId, classId, complete);
                return;
            }
            SaveCreateDisplayName(requested, requestId, classId, DisplayNameAttempts, complete);
        }

        private static string CreateDisplayName(string nickname) =>
            nickname + "#" + DisplayNameRandom.Next(100000).ToString("D5", CultureInfo.InvariantCulture);

        private static bool HasNicknameTag(string displayName, string nickname)
        {
            if (displayName == null || displayName.Length != nickname.Length + 6 ||
                !displayName.StartsWith(nickname + "#", StringComparison.Ordinal))
                return false;
            for (int i = nickname.Length + 1; i < displayName.Length; i++)
                if (displayName[i] < '0' || displayName[i] > '9') return false;
            return true;
        }

        private void SaveCreateDisplayName(string nickname, string requestId, string classId, int attemptsLeft,
            Action<DragonBreederCommandResult> complete)
        {
            string displayName = PlayerPrefs.GetString(PendingCreateDisplayNameKey);
            if (!HasNicknameTag(displayName, nickname))
            {
                displayName = CreateDisplayName(nickname);
                PlayerPrefs.SetString(PendingCreateDisplayNameKey, displayName);
                PlayerPrefs.Save();
            }
            PlayFabClientAPI.UpdateUserTitleDisplayName(new UpdateUserTitleDisplayNameRequest
            {
                DisplayName = displayName
            }, result =>
            {
                playerData.SetDisplayName(result.DisplayName);
                DataChanged?.Invoke();
                QueueCreate(requestId, classId, complete);
            }, error =>
            {
                if (error.Error == PlayFabErrorCode.NameNotAvailable)
                {
                    PlayerPrefs.DeleteKey(PendingCreateDisplayNameKey);
                    PlayerPrefs.Save();
                    if (attemptsLeft > 1)
                    {
                        SaveCreateDisplayName(nickname, requestId, classId, attemptsLeft - 1, complete);
                        return;
                    }
                }
                complete?.Invoke(Fail("DISPLAY_NAME_FAILED", error.GenerateErrorReport()));
            });
        }

        private static string ExistingCreateId(string classId, string nickname)
        {
            if (PlayerPrefs.GetString(PendingCreateClassKey) != classId ||
                PlayerPrefs.GetString(PendingCreateNicknameKey) != nickname) return null;
            return PlayerPrefs.GetString(PendingCreateIdKey, null);
        }

        private void QueueCreate(string requestId, string classId, Action<DragonBreederCommandResult> complete)
        {
            Enqueue("DB_CreateProfile", requestId, new { requestId, classId }, result =>
            {
                if (result.ok)
                {
                    PlayerPrefs.DeleteKey(PendingCreateIdKey);
                    PlayerPrefs.DeleteKey(PendingCreateClassKey);
                    PlayerPrefs.DeleteKey(PendingCreateNicknameKey);
                    PlayerPrefs.DeleteKey(PendingCreateDisplayNameKey);
                    PlayerPrefs.Save();
                }
                complete?.Invoke(result);
            });
        }

        public void SetActiveClass(int classIndex, Action<DragonBreederCommandResult> complete)
        {
            if (classIndex < 0 || classIndex >= ClassIds.Length)
            {
                complete?.Invoke(Fail("INVALID_CLASS"));
                return;
            }
            string requestId = Guid.NewGuid().ToString("N");
            Enqueue("DB_SetActiveClass", requestId,
                new { requestId, classId = ClassIds[classIndex] }, complete);
        }

        public void EnhanceEquipmentChunk(string pageKey, string instanceId, int maxAttempts,
            Action<DragonBreederCommandResult> complete)
        {
            ExecuteLocalEnhancement(pageKey, instanceId, maxAttempts, complete);
            return;
        }

        public void PreviewDragonGrowth(string pageKey, string instanceId, Action<DragonBreederCommandResult> complete)
        {
            complete(LocalGrowth(pageKey, instanceId, 0));
        }

        public void GrowDragon(string pageKey, string instanceId, int expectedLevel, string expectedRuleKey, int maxAttempts,
            Action<DragonBreederCommandResult> complete)
        {
            if (string.IsNullOrEmpty(pageKey) || string.IsNullOrEmpty(instanceId) || maxAttempts < 1 || maxAttempts > 500)
            { complete?.Invoke(Fail("INVALID_GROWTH")); return; }
            var preview = LocalGrowth(pageKey, instanceId, 0);
            if (!preview.ok || preview.growthPlan.startLevel != expectedLevel || preview.growthPlan.ruleKey != expectedRuleKey)
            { complete?.Invoke(Fail("GROWTH_QUOTE_CHANGED")); return; }
            complete?.Invoke(LocalGrowth(pageKey, instanceId, maxAttempts));
        }

        public void EnhanceEquipmentSingle(string pageKey, string instanceId,
            Action<DragonBreederCommandResult> complete)
        {
            ExecuteLocalEnhancement(pageKey, instanceId, 1, complete);
            return;
        }

        public void SetEquipmentLocked(string pageKey, string instanceId, bool locked,
            Action<DragonBreederCommandResult> complete)
        {
            if (string.IsNullOrEmpty(pageKey) || string.IsNullOrEmpty(instanceId))
            {
                complete?.Invoke(Fail("INVALID_EQUIPMENT"));
                return;
            }
            string requestId = Guid.NewGuid().ToString("N");
            Enqueue("DB_SetEquipmentLocked", requestId,
                new { requestId, pageKey, instanceId, locked }, complete);
        }

        public void SetLoadoutSlot(string kind, int slotIndex, string pageKey, string instanceId,
            Action<DragonBreederCommandResult> complete)
        {
            int count = kind == "equipment" ? 8 : kind == "dragon" ? 3 : 0;
            if (slotIndex < 0 || slotIndex >= count ||
                (!string.IsNullOrEmpty(instanceId) && string.IsNullOrEmpty(pageKey)))
            {
                complete?.Invoke(Fail("INVALID_LOADOUT_SLOT"));
                return;
            }
            string requestId = Guid.NewGuid().ToString("N");
            Enqueue("DB_SetLoadoutSlot", requestId,
                new { requestId, kind, slotIndex, pageKey, instanceId }, complete);
        }

        public bool PreviewLoadoutSlot(string kind, int slotIndex, string instanceId)
        {
            if (!IsReady || loadoutCommitPending || playerData.ActiveLoadout() == null) return false;
            if (!string.IsNullOrEmpty(instanceId))
            {
                if (kind == "equipment")
                {
                    DragonBreederEquipment item = playerData.FindEquipment(instanceId);
                    string[] slots = { "Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand" };
                    if (item == null || slotIndex < 0 || slotIndex >= slots.Length ||
                        !DragonBreeder.Lobby.CharacterEquipmentRules.CanEquip(item, playerData.Profile?.activeClassId, slotIndex) ||
                        !string.Equals(DragonBreeder.Lobby.CharacterUiIconCatalog.CanonicalEquipmentSlot(
                            item.equipmentSlot), slots[slotIndex], StringComparison.OrdinalIgnoreCase)) return false;
                }
                else if (kind == "dragon" && (playerData.FindDragon(instanceId) == null ||
                    DragonBreeder.Lobby.DragonUsage.InQuest(instanceId) || DragonBreeder.Lobby.DragonUsage.InNest(instanceId))) return false;
            }
            if (!playerData.StageLoadoutSlot(kind, slotIndex, instanceId)) return false;
            DataChanged?.Invoke();
            return true;
        }

        public bool PreviewActiveClass(int classIndex)
        {
            if (!IsReady || loadoutCommitPending || classIndex < 0 || classIndex >= ClassIds.Length ||
                !playerData.StageActiveClass(ClassIds[classIndex])) return false;
            DataChanged?.Invoke();
            return true;
        }

        // Compatibility entry: one final snapshot, never a sequence of class/slot commands.
        public bool CommitLoadoutDraft(Action<DragonBreederCommandResult> complete = null) =>
            CommitCharacterScreenChanges(complete);

        private static string[] NormalizeEmptySlots(string[] slots)
        {
            if (slots == null) return null;
            string[] normalized = new string[slots.Length];
            for (int i = 0; i < slots.Length; i++)
                normalized[i] = string.IsNullOrEmpty(slots[i]) ? null : slots[i];
            return normalized;
        }

        internal void RequestInventorySale(DragonBreeder.Lobby.ForgeSaleItem[] items, long? expectedGold,
            Action<DragonBreederCommandResult> complete)
        {
            if (!IsReady)
            {
                complete(Fail("PROFILE_NOT_READY", "플레이어 데이터를 불러오는 중입니다."));
                return;
            }
            var references = new List<object>(items.Length);
            foreach (var item in items)
            {
                if (item.kind == DragonBreeder.Lobby.ForgeSaleItemType.Egg || item.kind == DragonBreeder.Lobby.ForgeSaleItemType.Mineral)
                {
                    string kind = item.kind == DragonBreeder.Lobby.ForgeSaleItemType.Egg ? "egg" : "mineral";
                    references.Add(new { kind, resourceId = item.resourceId ?? "", item.grade, item.quantity });
                    continue;
                }
                string pageKey = playerData.FindEquipmentPageKey(item.instanceId);
                if (item.kind != DragonBreeder.Lobby.ForgeSaleItemType.Equipment || string.IsNullOrEmpty(pageKey) || item.quantity != 1)
                {
                    complete(Fail("INVALID_SALE_SELECTION", "판매 대상의 보유 정보가 변경되었습니다."));
                    return;
                }
                references.Add(new { pageKey, instanceId = item.instanceId });
            }
            if (!expectedGold.HasValue)
            {
                Send("DB_PreviewEquipmentSale", new { items = references }, complete);
                return;
            }
            string requestId = Guid.NewGuid().ToString("N");
            Enqueue("DB_SellEquipment", requestId, new { requestId, items = references, expectedGold = expectedGold.Value }, complete);
        }

        private void Enqueue(string name, string requestId, object parameters,
            Action<DragonBreederCommandResult> complete)
        {
            if (rejectedLocalSave != null && localChanges.IsDirty) {
                complete?.Invoke(LocalSaveRejected());
                return;
            }
            bool bindAccount = UsesServerTimedJobs || name.StartsWith("DB_Shop", StringComparison.Ordinal) ||
                name == "DB_UnlockCharacter" || name == "DB_SellEquipment";
#if UNITY_EDITOR
            bindAccount &= !DragonBreeder.Testing.OfflineUiSession.Enabled;
#endif
            commands.Enqueue(new QueuedCommand
            {
                Name = name, RequestId = requestId, Parameters = parameters, Complete = complete,
                ShopAccount = bindAccount ? playerData.PlayFabId : null,
                ShopTitle = bindAccount ? PlayFabSettings.staticSettings.TitleId : null,
                CurrencyOrigin = DragonBreeder.Lobby.CurrencyFlow.Current
            });
            SendNext();
        }

        private void SendNext()
        {
            bool readOnlyShopState = commands.Count > 0 && commands.Peek().Name == "DB_ShopState" && !localFlushRequested;
            if (readOnlyShopState && localSaveSending) return;
            if (!readOnlyShopState && (localChanges.IsDirty || playerData.HasLoadoutDraft && (commands.Count > 0 || localFlushRequested))) {
                if (commands.Count > 0 || localFlushRequested) FlushLocalChanges(true, true);
                return;
            }
            if (!IsLoaded || !recoveryComplete || commandInFlight || commands.Count == 0) return;
            QueuedCommand command = commands.Dequeue();
            if (command.ShopAccount != null && (command.ShopAccount != PlayFabLoginService.PlayerId || command.ShopTitle != PlayFabSettings.staticSettings.TitleId))
            {
                command.Complete?.Invoke(Fail("ACCOUNT_CHANGED")); SendNext(); return;
            }
            commandInFlight = true;
            Send(command.Name, command.Parameters, result =>
            {
                commandInFlight = false;
                if (command.ShopAccount != null && (command.ShopAccount != PlayFabLoginService.PlayerId || command.ShopTitle != PlayFabSettings.staticSettings.TitleId))
                {
                    command.Complete?.Invoke(Fail("ACCOUNT_CHANGED")); SendNext(); return;
                }
                if (result != null && result.ok)
                {
                    if (result.reloadRequired)
                    {
                        IsLoaded = false;
                        recoveryComplete = false;
                        LoadSnapshot();
                    }
                    else
                    {
                        ApplyCurrencyResult(result, command.CurrencyOrigin);
                        if (command.Name != "DB_PreviewDragonGrowth") DataChanged?.Invoke();
                    }
                }
                else if (NeedsReconciliation(result) || ShopNeedsReconciliation(command.Name, result))
                {
                    // The command may have committed while its response was lost.
                    // Read server state and finish its journal before sending another command.
                    IsLoaded = false;
                    recoveryComplete = false;
                    nextLoadAttempt = Time.unscaledTime + 2f;
                    Debug.LogWarning($"Command {command.Name} ({command.RequestId}) needs server reconciliation: {result?.code}; {result?.message}", this);
                }
                command.Complete?.Invoke(result ?? Fail("EMPTY_SERVER_RESPONSE"));
                SendNext();
            });
        }

        private static bool NeedsReconciliation(DragonBreederCommandResult result)
        {
            if (result == null) return true;
            switch (result.code)
            {
                case "NETWORK_ERROR":
                case "CLOUDSCRIPT_ERROR":
                case "INVALID_SERVER_RESPONSE":
                case "EMPTY_SERVER_RESPONSE":
                case "TRANSACTION_PENDING":
                case "CURRENCY_RECONCILIATION_REQUIRED":
                case "CORRUPT_PLAYER_DATA":
                case "SERVER_ERROR":
                    return true;
                default:
                    return false;
            }
        }

        private void Send(string name, object parameters, Action<DragonBreederCommandResult> complete)
        {
#if UNITY_EDITOR
            if (DragonBreeder.Testing.OfflineUiSession.Enabled)
            {
                var session = DragonBreeder.Testing.OfflineUiSession.Instance;
                if (session == null) complete(Fail("OFFLINE_TEST_NOT_READY"));
                else session.Respond(() => complete(session.Command(name, parameters)));
                return;
            }
#endif
            if (!cloudBackoff.CanSend(Time.realtimeSinceStartupAsDouble)) {
                StartCoroutine(SendAfterThrottle(name, parameters, complete));
                return;
            }
            string requestAccount = PlayFabLoginService.PlayerId;
            string requestTitle = PlayFabSettings.staticSettings.TitleId;
            void Respond(DragonBreederCommandResult response) {
                if (requestAccount != PlayFabLoginService.PlayerId || requestTitle != PlayFabSettings.staticSettings.TitleId) {
                    complete(Fail("ACCOUNT_CHANGED")); return;
                }
                if (response?.ok != true && CloudRequestBackoff.IsRetryableResponse(response?.code)) {
                    double delay = cloudBackoff.Throttled(Time.realtimeSinceStartupAsDouble, 0);
                    Debug.LogWarning($"CloudScript {name} response {response?.code}; retrying the same request after {delay:F1}s.", this);
                    StartCoroutine(SendAfterThrottle(name, parameters, complete, requestAccount, requestTitle));
                    return;
                }
                complete(response);
            }
#if UNITY_EDITOR
            if (requestTitle == DragonBreederDevApi.Title)
            {
                StartCoroutine(DragonBreederDevApi.Send(name, parameters, result =>
                {
                    if (CloudRequestBackoff.IsThrottleCode(result?.code))
                    {
                        if (requestAccount != PlayFabLoginService.PlayerId || requestTitle != PlayFabSettings.staticSettings.TitleId)
                            Respond(Fail("ACCOUNT_CHANGED"));
                        else RetryThrottledSend(name, parameters, complete, result.retryAfterSeconds);
                        return;
                    }
                    if (result?.ok == true) cloudBackoff.Succeeded();
                    Respond(result);
                }));
                return;
            }
#endif
            PlayFabClientAPI.ExecuteCloudScript(new ExecuteCloudScriptRequest
            {
                FunctionName = name,
                FunctionParameter = parameters,
                GeneratePlayStreamEvent = false
            }, result =>
            {
                if (requestAccount != PlayFabLoginService.PlayerId || requestTitle != PlayFabSettings.staticSettings.TitleId) {
                    Respond(Fail("ACCOUNT_CHANGED")); return;
                }
                bool throttled = ReadCloudThrottle(result, out double retryAfter);
                if (result.Logs != null)
                    foreach (var entry in result.Logs)
                        if (entry != null && string.Equals(entry.Level, "Error", StringComparison.OrdinalIgnoreCase)) {
                            var details = entry.Data == null ? null : Newtonsoft.Json.Linq.JToken.FromObject(entry.Data) as Newtonsoft.Json.Linq.JObject;
                            var apiError = details?["apiError"] as Newtonsoft.Json.Linq.JObject;
                            var diagnostic = apiError ?? new Newtonsoft.Json.Linq.JObject();
                            if (apiError == null && details != null)
                                foreach (var key in new[] {"code", "errorName", "stack", "apiError", "apiErrorCode", "apiErrorMessage"})
                                    if (details[key] != null) diagnostic[key] = details[key];
                            // Do not dump the request body/player documents from automatic API logs.
                            Debug.LogWarning($"CloudScript {name} revision {result.Revision}: {entry.Message}; {diagnostic}", this);
                        }
                if (throttled) { RetryThrottledSend(name, parameters, complete, retryAfter); return; }
                if (result.Error != null)
                {
                    Respond(Fail("CLOUDSCRIPT_ERROR", result.Error.Error + ": " + result.Error.Message + " " + result.Error.StackTrace));
                    return;
                }
                string json = result.FunctionResult as string;
                if (string.IsNullOrEmpty(json))
                {
                    Respond(Fail("INVALID_SERVER_RESPONSE"));
                    return;
                }
                DragonBreederCommandResult parsed;
                try { parsed = DragonBreederCommandResult.ParseServerJson(json); }
                catch (Exception exception) { Respond(Fail("INVALID_SERVER_RESPONSE", exception.Message)); return; }
                if (CloudRequestBackoff.IsThrottleCode(parsed?.code)) {
                    RetryThrottledSend(name, parameters, complete, parsed.retryAfterSeconds);
                    return;
                }
                if (parsed?.ok == true) cloudBackoff.Succeeded();
                Respond(parsed ?? Fail("EMPTY_SERVER_RESPONSE"));
            }, error => {
                if (requestAccount != PlayFabLoginService.PlayerId || requestTitle != PlayFabSettings.staticSettings.TitleId) {
                    Respond(Fail("ACCOUNT_CHANGED")); return;
                }
                if (error.HttpCode == 429 || CloudRequestBackoff.IsThrottleCode(error.Error.ToString()))
                    RetryThrottledSend(name, parameters, complete, error.RetryAfterSeconds ?? 0);
                else Respond(Fail("NETWORK_ERROR", error.GenerateErrorReport()));
            });
        }

        private static bool ReadCloudThrottle(ExecuteCloudScriptResult result, out double retryAfter)
        {
            retryAfter = 0;
            bool throttled = false;
            foreach (var entry in result.Logs ?? new List<LogStatement>()) {
                var details = entry?.Data == null ? null : Newtonsoft.Json.Linq.JToken.FromObject(entry.Data) as Newtonsoft.Json.Linq.JObject;
                var apiError = details?["apiError"] as Newtonsoft.Json.Linq.JObject;
                if ((int?)apiError?["code"] != 429 && !CloudRequestBackoff.IsThrottleCode((string)apiError?["error"])) continue;
                throttled = true;
                retryAfter = Math.Max(retryAfter, (double?)apiError?["retryAfterSeconds"] ?? 0);
            }
            return throttled;
        }

        private void RetryThrottledSend(string name, object parameters, Action<DragonBreederCommandResult> complete, double retryAfter)
        {
            double delay = cloudBackoff.Throttled(Time.realtimeSinceStartupAsDouble, retryAfter);
            Debug.LogWarning($"CloudScript {name} rate limited; retrying the same request after {delay:F1}s.", this);
            StartCoroutine(SendAfterThrottle(name, parameters, complete));
        }

        private System.Collections.IEnumerator SendAfterThrottle(string name, object parameters, Action<DragonBreederCommandResult> complete,
            string expectedAccount = null, string expectedTitle = null)
        {
            string account = expectedAccount ?? PlayFabLoginService.PlayerId;
            string title = expectedTitle ?? PlayFabSettings.staticSettings.TitleId;
            while (!cloudBackoff.CanSend(Time.realtimeSinceStartupAsDouble)) yield return null;
            if (account != PlayFabLoginService.PlayerId || title != PlayFabSettings.staticSettings.TitleId) {
                complete(Fail("ACCOUNT_CHANGED")); yield break;
            }
            Send(name, parameters, complete);
        }

        private static DragonBreederCommandResult Fail(string code, string message = null)
        {
            return new DragonBreederCommandResult { ok = false, code = code, message = message };
        }

#if UNITY_EDITOR
        public void InitializeOfflineTest(string account, System.Collections.Generic.Dictionary<string, UserDataRecord> documents, int gold, int ruby)
        {
            if (!DragonBreeder.Testing.OfflineUiSession.Enabled) throw new InvalidOperationException("Offline test mode is disabled.");
            commands.Clear(); loading = commandInFlight = loadoutCommitPending = false;
            playerData.Replace(account, "오프라인 테스트#00000", gold, ruby, documents);
            IsLoaded = recoveryComplete = true; DataChanged?.Invoke();
        }
        public void ApplyOfflineTest(DragonBreederCommandResult result)
        {
            if (!DragonBreeder.Testing.OfflineUiSession.Enabled) throw new InvalidOperationException("Offline test mode is disabled.");
            ApplyCurrencyResult(result, DragonBreeder.Lobby.CurrencyFlow.Current); DataChanged?.Invoke();
            if (result?.codexRewardRuby > 0) CodexRewardGranted?.Invoke(result.codexRewardRuby);
        }
#endif

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
