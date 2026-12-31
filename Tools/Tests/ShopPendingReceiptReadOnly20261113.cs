var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var shop = UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.ShopScreenController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
    .FirstOrDefault(s => s.gameObject.scene.IsValid() && s.gameObject.scene.isLoaded);
var provider = shop?.GetType().GetField("provider", flags).GetValue(shop) as DragonBreeder.Lobby.ShopOperations;
var receipt = provider?.Snapshot?.pendingResult;
var result = new { passed = true, receiptPresent = receipt != null, receipt?.success, kind = receipt?.kind.ToString(),
    receipt?.productId, receipt?.lotteryRevealed, receipt?.lotteryPayoutPending,
    serverAcknowledgmentRequired = receipt != null && provider.RequiresServerAcknowledgment(receipt.transactionId),
    receiptViewVisible = shop?.receiptView?.gameObject.activeInHierarchy, canAcknowledgeVisibleView = shop?.receiptView?.CanAcknowledge,
    actionLabel = shop?.refreshButton?.GetComponentInChildren<TMPro.TMP_Text>(true)?.text };
System.IO.File.WriteAllText("Docs/ShopMenu/20261113_LockDiagnosis/pending-receipt.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return result;
