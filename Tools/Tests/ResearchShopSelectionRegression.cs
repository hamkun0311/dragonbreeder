if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode required");
const string directory = "Docs/UiFixes/20261112_ResearchShop";
bool baseline = !System.IO.File.Exists(directory + "/baseline.json");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
int checks = 0;
void Check(bool value, string reason) { checks++; if (!value) throw new System.Exception(reason); }
var liveScenes = Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount)
    .Select(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i)).ToArray();
var dirty = liveScenes.Select(s => s.isDirty).ToArray();
var sceneHash = System.Security.Cryptography.SHA256.Create().ComputeHash(System.IO.File.ReadAllBytes("Assets/Scenes/Lobby_Scene.unity"));
var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/Lobby_Scene.unity");
DragonBreeder.Lobby.ShopCatalog runtimeCatalog = null;
try {
    var components = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).ToArray();
    var research = components.OfType<DragonBreeder.Lobby.ResearchScreenController>().Single();
    foreach (var old in research.GetComponents<DragonBreeder.Lobby.ResearchOperations>()) UnityEngine.Object.DestroyImmediate(old);
    var probe = research.gameObject.AddComponent<DragonBreeder.Tests.ResearchProbeOperations>();
    probe.state = research.catalog.entries.Select((d, i) => new DragonBreeder.Lobby.ResearchState {
        id = d.id, revision = "test-only", level = i % 3, hasQuote = true, canResearch = true,
        requiredFragments = 12, goldCost = 100, currentEffect = "current", nextEffect = "next"
    }).ToArray();
    typeof(DragonBreeder.Lobby.ResearchScreenController).GetMethod("Awake", flags).Invoke(research, null);
    research.screen.SetActive(true);
    probe.snapshotReads = 0;
    research.Refresh();
    int refreshReads = probe.snapshotReads;
    var entries = research.catalog.entries;
    research.Select(entries[0].id);
    var cards = research.content.GetComponentsInChildren<DragonBreeder.Lobby.ResearchCardView>(true).ToDictionary(c => c.name);
    var unrelated = cards[entries[2].id];
    unrelated.title.text = "untouched-card";
    var siblings = cards.Values.ToDictionary(c => c.name, c => c.transform.GetSiblingIndex());
    float scrollBefore = research.scroll.verticalNormalizedPosition;
    probe.snapshotReads = 0;
    research.Select(entries[1].id);
    int selectionReads = probe.snapshotReads;
    bool unrelatedPreserved = unrelated.title.text == "untouched-card";
    Check(cards[entries[1].id].selected.activeSelf && !cards[entries[0].id].selected.activeSelf, "Wrong selected card");
    Check(research.nameLabel.text.Contains(entries[1].displayName), "Selection detail stale");
    Check(cards.Values.All(c => siblings[c.name] == c.transform.GetSiblingIndex()), "Selection reordered cards");
    Check(research.scroll.verticalNormalizedPosition == scrollBefore, "Selection moved scroll");
    if (!baseline) {
        Check(refreshReads == 1, "Refresh repeatedly fetched the entire research snapshot");
        Check(selectionReads == 1, "Selection repeatedly fetched the entire research snapshot");
        Check(unrelatedPreserved, "Selection re-rendered unrelated cards");
        probe.snapshotReads = 0; research.Select(entries[1].id);
        Check(probe.snapshotReads == 0, "Repeated selection performed redundant work");
        probe.state.First(s => s.id == entries[1].id).level = 4;
        probe.Publish();
        Check(research.nameLabel.text.Contains("Lv.4"), "Provider update did not refresh selected detail");
        Check(cards[entries[1].id].level.text == "Lv.4", "Provider update left card stale");
    }
    Check(probe.calls == 0, "Selection submitted research");

    var shop = components.OfType<DragonBreeder.Lobby.ShopScreenController>().Single();
    foreach (var old in shop.GetComponents<DragonBreeder.Lobby.ShopOperations>()) UnityEngine.Object.DestroyImmediate(old);
    var shopProbe = shop.gameObject.AddComponent<ShopProbeOperations>();
    typeof(DragonBreeder.Lobby.ShopScreenController).GetMethod("Awake", flags).Invoke(shop, null);
    runtimeCatalog = shop.catalog;
    shopProbe.Seed(shop.catalog);
    var receipt = new DragonBreeder.Lobby.ShopPurchaseResult { success = true, transactionId = "test-only-unseen",
        productId = "lottery_bronze", kind = DragonBreeder.Lobby.ShopResultKind.Lottery, lotteryRank = 2, lotteryGold = 1500 };
    shopProbe.state.pendingResult = receipt;
    shop.Open();
    bool autoOpened = shop.receiptView.gameObject.activeSelf;
    if (!baseline) {
        Check(autoOpened && shop.HasPendingReceipt, "First open did not restore pending lottery");
        Check(shop.refreshButton.GetComponentInChildren<TMPro.TMP_Text>().text == "결과 확인", "Pending lottery has no explicit result action");
        shop.Refresh(); Check(shop.receiptView.gameObject.activeSelf, "Background refresh lost pending lottery");
        shop.Close(); Check(shop.IsOpen, "Shop closed around a mandatory lottery");
        shop.OpenGold(); Check(shop.receiptView.gameObject.activeSelf, "Gold shortcut lost pending lottery");
        shop.OpenRuby(); Check(shop.receiptView.gameObject.activeSelf, "Ruby shortcut lost pending lottery");
        shop.RecoverPending(); Check(shop.receiptView.gameObject.activeSelf, "Explicit result action did not show lottery");
        shop.DeferReceipt(); shop.Refresh(); Check(shop.receiptView.gameObject.activeSelf && shop.HasPendingReceipt, "Pending lottery was dismissible");
        // Simulate the first state arriving after the menu has already opened.
        typeof(DragonBreeder.Lobby.ShopScreenController).GetField("receipt", flags).SetValue(shop, null);
        shopProbe.state.pendingResult = null; shop.receiptView.Hide(); shop.Refresh();
        shopProbe.state.pendingResult = receipt; shop.Refresh();
        Check(shop.receiptView.gameObject.activeSelf && shop.HasPendingReceipt, "Late first state did not restore lottery");
        typeof(DragonBreeder.Lobby.ShopScreenController).GetMethod("PresentReceipt", flags).Invoke(shop, new object[] { receipt });
        Check(shop.receiptView.gameObject.activeSelf, "New purchase result no longer opens immediately");
        Check(shopProbe.state.pendingResult == receipt && !receipt.lotteryRevealed, "Display changed or acknowledged lottery");
    }
    Check(shopProbe.executions == 0 && shopProbe.acknowledgments == 0 && shopProbe.recoveries == 0, "Display submitted a transaction");
    var result = new { passed = true, baseline, checks, refreshSnapshotReads = refreshReads, selectionSnapshotReads = selectionReads,
        unrelatedCardPreserved = unrelatedPreserved, firstShopOpenDisplayedLottery = autoOpened };
    System.IO.Directory.CreateDirectory(directory);
    System.IO.File.WriteAllText(directory + (baseline ? "/baseline.json" : "/regression.json"), Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
    return result;
} finally {
    if (runtimeCatalog != null) {
        foreach (var shop in preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)))
            typeof(DragonBreeder.Lobby.ShopScreenController).GetField("runtimeCatalog", flags).SetValue(shop, null);
        UnityEngine.Object.DestroyImmediate(runtimeCatalog);
    }
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
    Check(liveScenes.Select(s => s.isDirty).SequenceEqual(dirty), "Loaded scene dirty state changed");
    Check(System.Security.Cryptography.SHA256.Create().ComputeHash(System.IO.File.ReadAllBytes("Assets/Scenes/Lobby_Scene.unity")).SequenceEqual(sceneHash), "Saved lobby changed");
}
