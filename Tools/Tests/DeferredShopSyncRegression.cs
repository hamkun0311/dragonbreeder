if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode required");
int checks = 0;
void Check(bool value, string reason) { checks++; if (!value) throw new System.Exception(reason); }
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var type = typeof(DragonBreeder.Backend.DragonBreederPlayerDataService);
var singleton = type.GetProperty("Instance"); var oldService = singleton.GetValue(null);
var sessionProperty = typeof(DragonBreeder.Testing.OfflineUiSession).GetProperty("Instance"); var oldSession = sessionProperty.GetValue(null);
string key = DragonBreeder.Testing.OfflineUiSession.EnabledKey; bool oldOffline = SessionState.GetBool(key, false);
var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/Lobby_Scene.unity");
try {
    SessionState.SetBool(key, true); sessionProperty.SetValue(null, null);
    var go = new GameObject("Temporary deferred shop data fixture");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, preview);
    var service = go.AddComponent<DragonBreeder.Backend.DragonBreederPlayerDataService>(); singleton.SetValue(null, service);
    void Set(string name, object value) => type.GetField(name, flags).SetValue(service, value);
    object Get(string name) => type.GetField(name, flags).GetValue(service);
    Set("<IsLoaded>k__BackingField", true); Set("recoveryComplete", true); Set("localRulesReady", true);
    service.Data.Replace("test-only-" + System.Guid.NewGuid().ToString("N"), "", 100000, 1000,
        new System.Collections.Generic.Dictionary<string, PlayFab.ClientModels.UserDataRecord>());
    int starts = 0, responses = 0; DragonBreeder.Lobby.MenuUiKey? owner = null;
    service.LocalSyncStarted += menu => { starts++; owner = menu; };
    service.LocalSyncResponded += () => responses++;
    Check(DragonBreeder.Lobby.ShopItemTable.TryLoad(out var table, out var error), error);
    int draws = 0;
    var lottery = new DragonBreeder.Lobby.LocalLottery(table.products, table.version,
        () => service.Data.DocumentJson(DragonBreeder.Lobby.LocalLottery.DocumentKey), () => service.Data.Gold, () => service.CanUseLocalEconomy,
        (json, delta) => service.ApplyLocalChanges(new[] { new DragonBreeder.Backend.DragonBreederDataChange { key = DragonBreeder.Lobby.LocalLottery.DocumentKey, json = json } }, delta),
        () => { draws++; return .99; });
    var quote = lottery.Preview("lottery_bronze");
    var receipt = lottery.Execute("lottery_bronze", quote.quoteId, "same-local-purchase");
    Check(receipt.success && service.Data.Gold == 99500, "Gold purchase not buffered locally");
    Check(lottery.Reveal(receipt.transactionId).newlyPaid && service.Data.Gold == 99600, "Payout not buffered locally");
    Check(lottery.Acknowledge(receipt.transactionId), "Local acknowledgment failed");
    Check(lottery.Acknowledge(receipt.transactionId) && draws == 1, "Repeat acknowledgment redrew the ticket");
    Check(Get("pendingLocalSave") == null && starts == 0 && service.HasUnsyncedLocalChanges, "Purchase/reveal/ack uploaded immediately");
    var operations = go.AddComponent<DragonBreeder.Lobby.PlayFabShopOperations>();
    operations.GetType().GetField("lottery", flags).SetValue(operations, lottery);
    Check(!operations.RequiresServerAcknowledgment(receipt.transactionId), "Local receipt incorrectly requires a server acknowledgment");
    Check(operations.RequiresServerAcknowledgment("legacy-server-receipt"), "Legacy authoritative receipt lost server verification");
    type.GetMethod("RetryPendingLocalSave", flags).Invoke(service, null);
    Check(Get("pendingLocalSave") == null && starts == 0, "New local shop changes started periodic upload");
    var shop = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)).Single();
    shop.screen.SetActive(true); shop.Close();
    var pending = Get("pendingLocalSave");
    Check(pending != null && starts == 1 && owner == DragonBreeder.Lobby.MenuUiKey.Shop, "Shop close did not submit its buffered state");
    var payload = Newtonsoft.Json.Linq.JObject.FromObject(pending);
    Check((int)payload["expectedGold"] == 100000 && (int)payload["gold"] == 99600, "Buffered wallet snapshot incorrect");
    Check(payload["documents"].Any(d => (string)d["key"] == DragonBreeder.Lobby.LocalLottery.DocumentKey), "Ledger missing from close snapshot");
    Check(responses == 0 && service.HasUnsyncedLocalChanges, "Failed response dismissed loading or cleared dirty state");
    var tracker = (DragonBreeder.Backend.LocalChangeTracker)Get("localChanges");
    Check(tracker.TryBegin(1000, true, out long generation), "Could not retry failed snapshot");
    Set("localSaveSending", true);
    type.GetMethod("CompleteLocalSave", flags).Invoke(service, new object[] { generation,
        new DragonBreeder.Backend.DragonBreederCommandResult { ok = true } });
    Check(responses == 1 && !service.HasUnsyncedLocalChanges && Get("pendingLocalSave") == null, "Success did not complete the original loading/save");
    shop.Close(); Check(starts == 1, "Closing an already closed shop submitted another save");
    foreach (string code in new[] { "NETWORK_ERROR", "CLOUDSCRIPT_ERROR", "INVALID_SERVER_RESPONSE", "EMPTY_SERVER_RESPONSE", "TRANSACTION_PENDING", "SERVER_ERROR" })
        Check(DragonBreeder.Backend.CloudRequestBackoff.IsRetryableResponse(code), "Communication failure is not retried: " + code);
    foreach (string code in new[] { "ACCOUNT_CHANGED", "SLOT_MISMATCH", "INSUFFICIENT_CURRENCY", "INVALID_REQUEST_ID", "REQUEST_ID_CONFLICT" })
        Check(!DragonBreeder.Backend.CloudRequestBackoff.IsRetryableResponse(code), "Confirmed rejection/account fence retried: " + code);
    var result = new { passed = true, checks, liveRequests = 0, draws, responses, writesToActualAccounts = 0 };
    System.IO.File.WriteAllText("Docs/ShopMenu/20261112_DeferredSync/regression.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
    return result;
} finally {
    SessionState.SetBool(key, oldOffline); sessionProperty.SetValue(null, oldSession); singleton.SetValue(null, oldService);
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
}
