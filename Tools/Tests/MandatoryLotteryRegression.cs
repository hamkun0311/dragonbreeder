if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode required");
int checks = 0;
void Check(bool value, string reason) { checks++; if (!value) throw new System.Exception(reason); }
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var liveScenes = Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount).Select(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i)).ToArray();
var dirty = liveScenes.Select(s => s.isDirty).ToArray();
var sceneHash = System.Security.Cryptography.SHA256.Create().ComputeHash(System.IO.File.ReadAllBytes("Assets/Scenes/Lobby_Scene.unity"));
var preview = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Scenes/Lobby_Scene.unity");
DragonBreeder.Lobby.ShopCatalog runtime = null;
try {
    var shop = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)).Single();
    foreach (var old in shop.GetComponents<DragonBreeder.Lobby.ShopOperations>()) UnityEngine.Object.DestroyImmediate(old);
    var provider = shop.gameObject.AddComponent<ShopProbeOperations>();
    var view = shop.receiptView;
    view.GetType().GetMethod("Awake", flags).Invoke(view, null);
    shop.GetType().GetMethod("Awake", flags).Invoke(shop, null);
    runtime = shop.catalog; provider.Seed(runtime);
    // Loading animation is outside this data test. The real local ledger acknowledgment uses no server loading.
    DragonBreeder.Lobby.MenuUiRegistry.For(shop).loading = null;
    void AllowInput() => view.GetType().GetField("revealedFrame", flags).SetValue(view, -1);
    var ticket = new DragonBreeder.Lobby.ShopPurchaseResult { success = true, transactionId = "unpaid-saved-ticket", productId = "lottery_bronze",
        kind = DragonBreeder.Lobby.ShopResultKind.Lottery, lotteryRank = 4, lotteryGold = 100, purchaseGold = 500,
        lotteryPayoutPending = true, canInstantReveal = true };
    provider.state.pendingResult = ticket;
    shop.Open(); AllowInput();
    Check(view.gameObject.activeSelf && view.lotteryPanel.activeSelf && shop.HasPendingReceipt, "Unfinished saved ticket did not open with the shop");
    int snapshotReads = provider.snapshotReads;
    shop.Refresh();
    Check(provider.snapshotReads == snapshotReads + 1, "Shop refresh read the same pending lottery snapshot more than once");
    Check(!view.dismissButton.gameObject.activeSelf, "Lottery still has a dismiss/X button");
    Check(!view.closeButton.interactable && !view.againButton.interactable && !view.CanAcknowledge, "Unrevealed ticket enables confirm/repeat");
    Check(!view.revealButton.gameObject.activeSelf, "Instant reveal bypasses mandatory scratching");
    int reveals = 0;
    bool payoutSucceeds = false;
    view.LotteryRevealRequested = () => {
        reveals++;
        if (payoutSucceeds) { ticket.lotteryRevealed = true; ticket.lotteryPayoutPending = false; }
        view.CompleteLotteryReveal(new DragonBreeder.Lobby.ShopLotteryRevealResult { success = payoutSucceeds, result = payoutSucceeds ? ticket : null }, true);
    };
    view.closeButton.onClick.Invoke(); view.againButton.onClick.Invoke(); view.dismissButton.onClick.Invoke(); view.revealButton.onClick.Invoke();
    shop.AcknowledgeReceipt(false); shop.AcknowledgeReceipt(true); shop.DeferReceipt(); shop.Close();
    Check(provider.acknowledgments == 0 && reveals == 0 && !view.scratch.IsRevealed, "A button closed or revealed an unscratched ticket");
    Check(shop.IsOpen && view.gameObject.activeSelf && provider.state.pendingResult == ticket, "Back/dismiss/shop-close bypassed the ticket");
    view.scratch.Reveal(); AllowInput();
    Check(reveals == 1 && !view.CanAcknowledge && !view.closeButton.interactable && !view.againButton.interactable, "Failed payout enabled confirm/repeat");
    Check(view.revealButton.gameObject.activeSelf, "Failed payout has no retry action");
    view.SetAcknowledging(false);
    Check(!view.closeButton.interactable && !view.againButton.interactable, "Acknowledgment reset enabled unpaid buttons");
    payoutSucceeds = true; view.revealButton.onClick.Invoke(); AllowInput();
    Check(reveals == 2 && view.CanAcknowledge && view.closeButton.interactable && view.againButton.interactable, "Paid, scratched ticket did not enable confirm/repeat");
    Check(!view.dismissButton.gameObject.activeSelf && !view.revealButton.gameObject.activeSelf, "Paid ticket restored dismiss/instant-reveal");
    shop.DeferReceipt(); shop.Close();
    Check(shop.IsOpen && view.gameObject.activeSelf, "Paid ticket closed without explicit acknowledgment");
    provider.failAcknowledgment = true; view.closeButton.onClick.Invoke(); AllowInput();
    Check(provider.acknowledgments == 1 && shop.HasPendingReceipt && view.gameObject.activeSelf && view.CanAcknowledge, "Failed acknowledgment discarded the ticket");
    provider.failAcknowledgment = false; view.closeButton.onClick.Invoke();
    Check(provider.acknowledgments == 2 && provider.state.pendingResult == null && !shop.HasPendingReceipt && !view.gameObject.activeSelf, "Confirm did not acknowledge and close once");
    Check(provider.executions == 0, "Confirm unexpectedly purchased another ticket");
    // Paid results restored after restart enable confirmation without replaying payout.
    ticket.transactionId = "paid-saved-ticket"; provider.state.pendingResult = ticket; shop.Refresh(); AllowInput();
    Check(view.gameObject.activeSelf && view.scratch.IsRevealed && view.CanAcknowledge && reveals == 2, "Paid restored ticket repaid or stayed blocked");
    view.Show(ticket, null, true); AllowInput(); view.againButton.onClick.Invoke();
    Check(provider.acknowledgments == 3 && provider.state.pendingResult == null && !view.gameObject.activeSelf, "Repeat did not acknowledge the old ticket before next purchase");
    // A state arriving after first open must also restore the mandatory ticket.
    ticket.lotteryRevealed = false; ticket.lotteryPayoutPending = true; ticket.transactionId = "late-saved-ticket";
    provider.state.pendingResult = ticket; shop.Refresh();
    Check(view.gameObject.activeSelf && !view.closeButton.interactable && !view.againButton.interactable, "Late recovered unpaid ticket did not restore its locks");
    var chest = new DragonBreeder.Lobby.ShopPurchaseResult { kind = DragonBreeder.Lobby.ShopResultKind.Chest, rewards = Array.Empty<DragonBreeder.Lobby.ShopReward>() };
    view.Show(chest, null, false);
    Check(view.dismissButton.gameObject.activeSelf, "Lottery close policy leaked into chest results");
    var result = new { passed = true, checks, liveRequests = 0, realAccountWrites = 0, playModeEntered = false };
    System.IO.File.WriteAllText("Docs/ShopMenu/20261113_MandatoryScratch/regression.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
    return result;
} finally {
    if (runtime != null) {
        foreach (var shop in preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DragonBreeder.Lobby.ShopScreenController>(true)))
            shop.GetType().GetField("runtimeCatalog", flags).SetValue(shop, null);
        UnityEngine.Object.DestroyImmediate(runtime);
    }
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
    Check(liveScenes.Select(s => s.isDirty).SequenceEqual(dirty), "Loaded scene dirty state changed");
    Check(System.Security.Cryptography.SHA256.Create().ComputeHash(System.IO.File.ReadAllBytes("Assets/Scenes/Lobby_Scene.unity")).SequenceEqual(sceneHash), "Saved lobby changed");
}
