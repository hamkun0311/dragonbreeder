if (!EditorApplication.isPlaying || !DragonBreeder.Testing.OfflineUiSession.Enabled) throw new System.Exception("Offline Play required");
var session = DragonBreeder.Testing.OfflineUiSession.Instance;
var service = DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
var shop = UnityEngine.Object.FindFirstObjectByType<DragonBreeder.Lobby.ShopScreenController>();
shop.Open(); shop.SelectCategory(DragonBreeder.Lobby.ShopCategory.Lottery);
int checks = 0;
void Check(bool value, string reason) { checks++; if (!value) throw new System.Exception(reason); }
var cards = shop.content.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true).Where(c => c.gameObject.activeSelf).ToArray();
session.SetFunds(0, 1000); shop.Refresh();
Check(cards.All(c => !c.buyButton.interactable), "Unaffordable lottery enabled");
Check(shop.statusLabel.text.Contains("골드가 부족"), "Insufficient gold reason hidden");
session.SetFunds(100000, 1000); shop.Refresh();
Check(cards.All(c => c.buyButton.interactable), "Funded lottery remains disabled");
Check(string.IsNullOrEmpty(shop.statusLabel.text), "Stale wallet error remains");
Check(service.Data.StageLoadoutSlot("equipment", 0, null), "Cannot create offline draft"); shop.Refresh();
Check(cards.All(c => !c.buyButton.interactable), "Draft readiness guard changed");
Check(shop.statusLabel.text.Contains("장착 정보를 저장하거나 취소"), "Draft guard is silent");
service.Data.ClearLoadoutDraft(); shop.Refresh();
Check(cards.All(c => c.buyButton.interactable), "Cleared draft remains blocked");
// Error formatting is pure: no live login, file access or PlayFab calls.
var formatter = typeof(DragonBreeder.Lobby.PlayFabShopOperations).GetMethod("FailureNotice", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
string cloud = (string)formatter.Invoke(null, new object[] { new DragonBreeder.Backend.DragonBreederCommandResult { code = "CLOUDSCRIPT_ERROR" } });
Check(cloud.Contains("CLOUDSCRIPT_ERROR"), "CloudScript error cannot be distinguished");
string empty = (string)formatter.Invoke(null, new object[] { null });
Check(empty.Contains("INVALID_SHOP_RESPONSE"), "Empty shop response not diagnosed");
Check(shop.GetComponent<DragonBreeder.Lobby.PlayFabShopOperations>() == null, "Production provider attached to offline session");
// Exercise the real polling decision synchronously without a login. Prepare exits
// before persistence/HTTP, and no Editor update can run inside this eval call.
Check(!DragonBreeder.Backend.PlayFabLoginService.IsLoggedIn, "Live login must not be present in offline fixture");
var probe = shop.gameObject.AddComponent<DragonBreeder.Lobby.PlayFabShopOperations>();
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
void Set(string name, object value) => probe.GetType().GetField(name, flags).SetValue(probe, value);
var update = probe.GetType().GetMethod("Update", flags);
int attempted = 0; probe.Changed += () => attempted++;
try {
    Set("account", service.Data.PlayFabId); Set("title", PlayFab.PlayFabSettings.staticSettings.TitleId);
    Set("gold", service.Data.Gold); Set("ruby", service.Data.Ruby);
    UnityEditor.SessionState.SetBool(DragonBreeder.Testing.OfflineUiSession.EnabledKey, false);
    update.Invoke(probe, null); Check(attempted == 1, "Unready open shop does not retry at unchanged balance");
    Set("retryAfter", Time.unscaledTime + 100); update.Invoke(probe, null); Check(attempted == 1, "Retry delay ignored");
    Set("retryAfter", 0f); Set("busy", true); update.Invoke(probe, null); Check(attempted == 1, "In-flight request duplicated");
    Set("busy", false); shop.Close(); update.Invoke(probe, null); Check(attempted == 1, "Closed shop polls unready state");
} finally {
    UnityEditor.SessionState.SetBool(DragonBreeder.Testing.OfflineUiSession.EnabledKey, true);
    UnityEngine.Object.DestroyImmediate(probe);
}
System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261106_Availability");
System.IO.File.WriteAllText("Docs/ShopMenu/20261106_Availability/play-validation.json", Newtonsoft.Json.JsonConvert.SerializeObject(new { passed = true, checks }));
return new { passed = true, checks };
