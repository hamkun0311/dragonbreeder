if (UnityEditor.EditorApplication.isPlaying) throw new System.Exception("Edit Mode only");
int checks = 0;
void Check(bool ok, string reason) { checks++; if (!ok) throw new System.Exception(reason); }
var scenes = new System.Collections.Generic.List<object>();
for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++) {
    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
    scenes.Add(new { path = scene.path, loaded = scene.isLoaded, dirty = scene.isDirty });
}
var controllers = UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.ShopScreenController>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None);
var preview = default(UnityEngine.SceneManagement.Scene);
bool previewOpened = false;
try {
if (controllers.Length == 0) {
    preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/Lobby_Scene.unity");
    previewOpened = true;
    controllers = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)).ToArray();
}
Check(controllers.Length > 0, "Saved Lobby has no shop controller");
foreach (var shop in controllers) {
    Check(shop.screen != null && shop.receiptView != null, "Shop screen/receipt reference missing");
    var entry = DragonBreeder.Lobby.MenuUiRegistry.For(shop);
    Check(entry != null && entry.loading != null && entry.dialog != null, "Shop-owned loading/dialog reference missing");
    var view = shop.receiptView;
    Check(view.scratch != null && view.closeButton != null && view.dismissButton != null && view.againButton != null, "Receipt controls missing");
    Check(view.rewardPrefab != null && view.rewardsContent != null && view.rewardPanel != null && view.openingPanel != null, "Chest result references missing");
}
var source = System.IO.File.ReadAllText("Assets/_DragonBreeder/Scripts/Lobby/ShopScreenController.cs");
Check(source.Contains("FlushLocalChanges(menu: MenuUiKey.Shop)"), "Shop close/menu navigation does not save buffered changes");
Check(source.Contains("receiptView.DismissRequested = DeferReceipt"), "Receipt X close still acknowledges results");
var provider = System.IO.File.ReadAllText("Assets/_DragonBreeder/Scripts/Lobby/PlayFabShopOperations.cs");
Check(!provider.Contains("Service.CommitLocalShop") && provider.Contains("Service.ApplyLocalShopChanges"), "Lottery acknowledgment must retain its checkpoint without uploading immediately");
var checkpoint = System.IO.File.ReadAllText("Assets/_DragonBreeder/Scripts/PlayFab/ShopLocalCheckpointStore.cs");
Check(checkpoint.Contains("stream.Flush(true)") && checkpoint.Contains("File.Replace"), "Durable atomic checkpoint missing");
Check(DragonBreeder.Lobby.ShopItemTable.TryLoad(out var table, out var error), error);
Check(table.products.Length == 19, "CSV product count changed");
var report = new { passed = true, checks, shopControllers = controllers.Length, scenes };
System.IO.File.WriteAllText("Docs/ShopMenu/20261110_ActionSync/serialization-validation.json", Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented));
return report;
} finally {
    if (previewOpened) UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
}
