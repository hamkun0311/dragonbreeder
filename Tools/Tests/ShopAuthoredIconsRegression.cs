if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode required");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
int checks = 0;
void Check(bool value, string reason) { checks++; if (!value) throw new System.Exception(reason); }
var liveScenes = Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount)
    .Select(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i)).ToArray();
var dirty = liveScenes.Select(s => s.isDirty).ToArray();
var sceneHash = System.Security.Cryptography.SHA256.Create().ComputeHash(System.IO.File.ReadAllBytes("Assets/Scenes/Lobby_Scene.unity"));
var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/Lobby_Scene.unity");
DragonBreeder.Lobby.ShopCatalog runtime = null;
DragonBreeder.Lobby.ShopCatalog artwork = null;
string artworkBefore = null;
try {
    var shop = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)).Single();
    foreach (var operations in shop.GetComponents<DragonBreeder.Lobby.ShopOperations>()) UnityEngine.Object.DestroyImmediate(operations);
    artwork = shop.catalog;
    artworkBefore = EditorJsonUtility.ToJson(artwork);
    var cards = shop.content.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true).ToDictionary(c => c.name);
    // A missing scene card must still receive its catalog artwork when created at runtime.
    const string missingId = "gold_5000";
    var missingIcon = artwork.products.First(p => p.id == missingId).icon;
    UnityEngine.Object.DestroyImmediate(cards[missingId].gameObject);
    cards.Remove(missingId);
    // An explicitly empty authored sprite also takes priority over the catalog.
    cards["ruby_pass"].icon.sprite = null;
    var authored = cards.ToDictionary(pair => pair.Key, pair => pair.Value.icon.sprite);
    typeof(DragonBreeder.Lobby.ShopScreenController).GetMethod("Awake", flags).Invoke(shop, null);
    runtime = shop.catalog;
    Check(runtime != artwork, "Original artwork catalog used as mutable runtime data");
    Check(string.IsNullOrEmpty(shop.CatalogError), shop.CatalogError);
    foreach (var pair in authored)
        Check(runtime.products.First(p => p.id == pair.Key).icon == pair.Value, "Runtime icon ignored authored card: " + pair.Key);
    Check(DragonBreeder.Lobby.ShopItemTable.TryLoad(out var csv, out var error), error);
    foreach (var product in runtime.products) {
        var rule = csv.products.First(p => p.id == product.id);
        // Icons are the sole override; all CSV product fields must remain identical.
        var icon = product.icon;
        product.icon = null;
        Check(JsonUtility.ToJson(product) == JsonUtility.ToJson(rule), "Product rules changed: " + product.id);
        product.icon = icon;
    }
    shop.screen.SetActive(true);
    foreach (DragonBreeder.Lobby.ShopCategory category in Enum.GetValues(typeof(DragonBreeder.Lobby.ShopCategory))) {
        shop.SelectCategory(category);
        foreach (var pair in cards)
            Check(pair.Value.icon.sprite == authored[pair.Key], "Refresh replaced authored sprite: " + pair.Key);
    }
    shop.SelectCurrency(false); shop.SelectCurrency(true); shop.Refresh();
    foreach (var pair in cards)
        Check(pair.Value.icon.sprite == authored[pair.Key], "Currency navigation replaced authored sprite: " + pair.Key);
    var created = shop.content.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true).Single(c => c.name == missingId);
    Check(created.icon.sprite == missingIcon, "New card lost catalog fallback icon");
    Check(cards["ruby_pass"].icon.sprite == null && !cards["ruby_pass"].icon.enabled, "Empty authored icon was repopulated");
    Check(runtime.products.First(p => p.id == "chest_daily").icon == authored["chest_daily"], "Chest opening uses different artwork");
    Check(EditorJsonUtility.ToJson(artwork) == artworkBefore, "Original catalog asset modified");
    var result = new { passed = true, checks, authoredCards = authored.Count, dynamicallyCreatedCards = 1,
        originalCatalogPreserved = true, productRulesPreserved = true };
    System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261112_AuthoredIcons");
    System.IO.File.WriteAllText("Docs/ShopMenu/20261112_AuthoredIcons/regression.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
    return result;
} finally {
    if (runtime != null) {
        foreach (var shop in preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)))
            typeof(DragonBreeder.Lobby.ShopScreenController).GetField("runtimeCatalog", flags).SetValue(shop, null);
        UnityEngine.Object.DestroyImmediate(runtime);
    }
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
    Check(liveScenes.Select(s => s.isDirty).SequenceEqual(dirty), "Loaded scene dirty state changed");
    Check(System.Security.Cryptography.SHA256.Create().ComputeHash(System.IO.File.ReadAllBytes("Assets/Scenes/Lobby_Scene.unity")).SequenceEqual(sceneHash), "Saved lobby changed");
    if (artwork != null) Check(EditorJsonUtility.ToJson(artwork) == artworkBefore, "Original catalog asset changed");
}
