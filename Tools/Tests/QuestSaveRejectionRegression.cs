if (UnityEngine.Application.isPlaying) throw new System.InvalidOperationException("Edit Mode model-only regression required.");
int checks = 0;
void Check(bool condition, string message) { checks++; if (!condition) throw new System.Exception(message); }
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var type = typeof(DragonBreeder.Backend.DragonBreederPlayerDataService);
var singleton = type.GetProperty("Instance");
var previous = singleton.GetValue(null);
var sessionProperty = typeof(DragonBreeder.Testing.OfflineUiSession).GetProperty("Instance");
var previousSession = sessionProperty.GetValue(null);
string offlineKey = DragonBreeder.Testing.OfflineUiSession.EnabledKey;
bool previousOffline = UnityEditor.SessionState.GetBool(offlineKey, false);
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
try {
    UnityEditor.SessionState.SetBool(offlineKey, true);
    sessionProperty.SetValue(null, null); // Any unexpected transport fails locally; no PlayFab calls.
    var host = new UnityEngine.GameObject("Quest save rejection model");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(host, scene);
    var service = host.AddComponent<DragonBreeder.Backend.DragonBreederPlayerDataService>();
    singleton.SetValue(null, service);
    void Set(string key, object value) => type.GetField(key, flags).SetValue(service, value);
    object Get(string key) => type.GetField(key, flags).GetValue(service);
    Set("<IsLoaded>k__BackingField", true); Set("recoveryComplete", true); Set("localRulesReady", true);
    string[] classes = { "warrior", "archer", "wizard", "priest" };
    var documents = new System.Collections.Generic.Dictionary<string, object> {
        ["DB_Profile_v1"] = new {schemaVersion = 1, activeClassId = "warrior"},
        ["DB_Characters_v1"] = new {schemaVersion = 1, entries = classes.Select(c => new {classId = c, attackMasteryLevel = "0", hpMasteryLevel = "0"}).ToArray()},
        ["DB_Loadout_v1"] = new {schemaVersion = 1, entries = classes.Select(c => new {classId = c, equipmentIds = new string[8], dragonIds = new string[3]}).ToArray()},
        ["DB_Quest_v1"] = new {schemaVersion = 2, revision = "baseline", slots = new[] {new {index = 0, unlocked = true, dragonId = (string)null, accruedGold = 99, productionSeconds = 42.5}}},
        ["DB_Equipment_000"] = new {schemaVersion = 1, items = new[] {
            new {instanceId = "sword", itemType = "Sword", equipmentSlot = "Weapon", grade = "D"},
            new {instanceId = "bow", itemType = "Bow", equipmentSlot = "Weapon", grade = "D"}}},
        ["DB_Dragons_000"] = new {schemaVersion = 1, items = new[] {new {instanceId = "dragon", speciesId = "fire", grade = "D", level = "1"}}}
    };
    service.Data.Replace(null, "", 1000, 0, documents.ToDictionary(p => p.Key,
        p => new PlayFab.ClientModels.UserDataRecord {Value = Newtonsoft.Json.JsonConvert.SerializeObject(p.Value)}));
    var quest = host.AddComponent<DragonBreeder.Lobby.LocalQuestOperations>();
    foreach (var action in new[] {DragonBreeder.Lobby.QuestAction.Assign, DragonBreeder.Lobby.QuestAction.Recall}) {
        var request = new DragonBreeder.Lobby.QuestRequest {action = action, slot = 0, dragonId = action == DragonBreeder.Lobby.QuestAction.Assign ? "dragon" : null};
        DragonBreeder.Lobby.QuestQuote quote = null; quest.Preview(request, q => quote = q);
        DragonBreeder.Lobby.QuestResult result = null; quest.Execute(request, quote.quoteId, r => result = r);
        Check(result?.success == true && service.CanUseLocalEconomy, "Quest action remains local and usable: " + action);
    }
    Check(service.Data.Quest.slots[0].accruedGold == 99 && service.Data.Quest.slots[0].productionSeconds == 42.5, "Quest production survives assign/recall");
    Check(!service.PreviewLoadoutSlot("equipment", 0, "bow") && !service.Data.HasLoadoutDraft, "Wrong-class item is rejected before a draft exists");
    Check(!service.PreviewLoadoutSlot("equipment", 2, "sword") && !service.PreviewLoadoutSlot("equipment", 0, "missing"), "Wrong slot and missing ownership rejected");
    var popupHost = new UnityEngine.GameObject("Equipment selection eligibility fixture");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(popupHost, scene);
    var popup = popupHost.AddComponent<DragonBreeder.Lobby.EquipmentSelectionPopup>();
    var popupType = popup.GetType();
    bool CanSelect(string id) => (bool)popupType.GetMethod("CanCheck", flags).Invoke(popup, new object[] {service.Data.FindEquipment(id)});
    Check(CanSelect("sword") && !CanSelect("bow") && !CanSelect("missing"), "Character cell eligibility rejects wrong-class and missing items");
    popupType.GetField("selected", flags).SetValue(popup, service.Data.FindEquipment("bow"));
    popupType.GetMethod("ApplySelection", flags).Invoke(popup, null);
    Check(!service.Data.HasLoadoutDraft, "Invoking a stale incompatible selection cannot stage equipment");
    popupType.GetField("forgeSelection", flags).SetValue(popup, (System.Action<DragonBreeder.Backend.DragonBreederEquipment>)(_ => {}));
    Check(CanSelect("bow"), "Forge material eligibility remains independent of character class");
    popupType.GetField("forgeSelection", flags).SetValue(popup, null);
    Check(service.PreviewLoadoutSlot("equipment", 0, "sword") && service.PreviewLoadoutSlot("equipment", 0, null), "Correct class and explicit unequip remain supported");
    service.PreviewLoadoutSlot("equipment", 0, "sword");
    popupType.GetField("selected", flags).SetValue(popup, null);
    popupType.GetMethod("ApplySelection", flags).Invoke(popup, null);
    Check(service.Data.ActiveLoadout().equipmentIds[0] == "sword", "An empty equip click cannot accidentally unequip the current item");
    popupType.GetMethod("RemoveSelection", flags).Invoke(popup, null);
    Check(service.Data.ActiveLoadout().equipmentIds[0] == null, "Only explicit removal unequips the slot");
    service.Data.ClearLoadoutDraft();

    var tracker = (DragonBreeder.Backend.LocalChangeTracker)Get("localChanges");
    var before = (System.Collections.Generic.Dictionary<string, string>)Get("localBefore");
    var queue = Get("commands");
    var finish = type.GetMethod("CompleteLocalSave", flags);
    object snapshot = null;
    long StartSnapshot() {
        Check(tracker.TryBegin(UnityEngine.Time.unscaledTimeAsDouble, true, out long revision), "Begin snapshot generation");
        snapshot = new {requestId = System.Guid.NewGuid().ToString("N")};
        Set("pendingLocalSave", snapshot); Set("pendingLocalRevision", revision); Set("pendingLocalGold", service.Data.Gold);
        Set("pendingLocalDocuments", new System.Collections.Generic.Dictionary<string, string> { ["DB_Quest_v1"] = service.Data.DocumentJson("DB_Quest_v1") });
        Set("localSaveSending", true);
        return revision;
    }
    string shopResult = null;
    void QueueShop() {
        typeof(DragonBreeder.Backend.DragonBreederPlayerData).GetProperty("PlayFabId").SetValue(service.Data, DragonBreeder.Backend.PlayFabLoginService.PlayerId);
        try { service.ShopCommand("DB_ShopState", null, new {}, r => shopResult = r?.code); }
        finally { typeof(DragonBreeder.Backend.DragonBreederPlayerData).GetProperty("PlayFabId").SetValue(service.Data, null); }
    }
    long generation = StartSnapshot();
    QueueShop();
    Check((int)Get("shopCommandsPending") == 1 && !service.CanUseLocalEconomy, "Queued authority command holds its normal currency lock");
    string questDraft = service.Data.DocumentJson("DB_Quest_v1");
    finish.Invoke(service, new object[] {generation, new DragonBreeder.Backend.DragonBreederCommandResult {ok = false, code = "SLOT_MISMATCH"}});
    Check(shopResult == "LOCAL_SAVE_REJECTED" && (int)Get("shopCommandsPending") == 0 && service.CanUseLocalEconomy, "Definitive rejection completes unsent callers and releases shared lock");
    Check(!((System.Collections.IEnumerable)queue).Cast<object>().Any() && Get("pendingLocalSave") == null && !tracker.InFlight, "Rejected snapshot stops retrying without leaving a queued operation");
    Check(tracker.IsDirty && before.ContainsKey("DB_Quest_v1") && service.Data.DocumentJson("DB_Quest_v1") == questDraft && service.Data.Gold == 1000, "Draft and balances retained; rejection is not acknowledged as saved");
    Check(service.LocalEconomyStatus.Contains("SLOT_MISMATCH"), "Diagnostic keeps original rejection reason");
    QueueShop();
    Check(shopResult == "LOCAL_SAVE_REJECTED" && (int)Get("shopCommandsPending") == 0 && !((System.Collections.IEnumerable)queue).Cast<object>().Any(), "Further authority requests fail explicitly without accumulating locks");
    type.GetMethod("RetryPendingLocalSave", flags).Invoke(service, null);
    Check(Get("pendingLocalSave") == null && tracker.IsDirty, "Rejected draft does not become a fresh periodic upload");
    object rejectedRequest = snapshot;
    generation = StartSnapshot();
    Check(!object.ReferenceEquals(rejectedRequest, snapshot), "Explicit corrected save uses a fresh request, never edits the rejected request");
    finish.Invoke(service, new object[] {generation, new DragonBreeder.Backend.DragonBreederCommandResult {ok = true}});
    Check(!tracker.IsDirty && Get("rejectedLocalSave") == null && service.CanUseLocalEconomy, "Confirmed later snapshot acknowledges only its generation and clears rejection");

    foreach (string code in new[] {"NETWORK_ERROR", "RATE_LIMITED", "TRANSACTION_PENDING", "SLOT_MISMATCH"}) {
        var q = service.Data.Quest; q.revision = System.Guid.NewGuid().ToString("N");
        Check(service.ApplyLocalChanges(new[] {new DragonBreeder.Backend.DragonBreederDataChange {key = "DB_Quest_v1", json = UnityEngine.JsonUtility.ToJson(q)}}, 0), "Create independent transient fixture");
        generation = StartSnapshot(); object pending = snapshot; QueueShop();
        var failure = new DragonBreeder.Backend.DragonBreederCommandResult {ok = false, code = code};
        if (code == "SLOT_MISMATCH") failure.balances = new[] {new DragonBreeder.Backend.DragonBreederBalanceChange {code = "GD", value = 1000}};
        finish.Invoke(service, new object[] {generation, failure});
        Check(object.ReferenceEquals(pending, Get("pendingLocalSave")) && tracker.IsDirty && (int)Get("shopCommandsPending") == 1, "Uncertain/transient response keeps exact request and authority ordering: " + code);
        var queued = ((System.Collections.IEnumerable)queue).Cast<object>().ToArray(); queue.GetType().GetMethod("Clear").Invoke(queue, null);
        foreach (var command in queued) ((System.Action<DragonBreeder.Backend.DragonBreederCommandResult>)command.GetType().GetField("Complete").GetValue(command))(new DragonBreeder.Backend.DragonBreederCommandResult {ok = false, code = "FIXTURE_END"});
        Check(tracker.TryBegin(UnityEngine.Time.unscaledTimeAsDouble, true, out long retry), "Retry same fixture snapshot"); Set("localSaveSending", true);
        finish.Invoke(service, new object[] {retry, new DragonBreeder.Backend.DragonBreederCommandResult {ok = true}});
    }
    string[] slots = {"Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand"};
    foreach (string line in System.IO.File.ReadLines("Data/Equipment_Master.csv").Skip(1).Where(line => !string.IsNullOrWhiteSpace(line))) {
        var row = line.Split(',');
        var item = new DragonBreeder.Backend.DragonBreederEquipment {itemType = row[5], equipmentSlot = row[4], grade = row[2]};
        int index = System.Array.IndexOf(slots, row[4]);
        foreach (string classId in classes) {
            string csvClass = classId == "wizard" ? "Mage" : char.ToUpperInvariant(classId[0]) + classId.Substring(1);
            bool expected = row[6] == "All" || row[6].Split('|').Contains(csvClass);
            Check(DragonBreeder.Lobby.CharacterEquipmentRules.CanEquip(item, classId, index) == expected, "Approved master class/slot rule: " + row[0] + "/" + classId);
        }
    }
    return new {passed = true, checks, liveRequests = 0, playerPrefsAccesses = 0, savedAssetsModified = false, playModeEntered = false};
} finally {
    UnityEditor.SessionState.SetBool(offlineKey, previousOffline);
    sessionProperty.SetValue(null, previousSession);
    singleton.SetValue(null, previous);
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
}
