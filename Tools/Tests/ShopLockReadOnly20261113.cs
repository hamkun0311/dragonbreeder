var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var service = DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
object Field(object instance, string name) => instance?.GetType().GetField(name, flags)?.GetValue(instance);
var shop = UnityEngine.Object.FindObjectsByType<DragonBreeder.Lobby.ShopScreenController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
    .FirstOrDefault(s => s.gameObject.scene.IsValid() && s.gameObject.scene.isLoaded);
var provider = Field(shop, "provider") as DragonBreeder.Lobby.ShopOperations;
var state = provider?.Snapshot;
var receipt = Field(shop, "receipt") as DragonBreeder.Lobby.ShopPurchaseResult;
var tracker = Field(service, "localChanges") as DragonBreeder.Backend.LocalChangeTracker;
var result = new { passed = true, playing = EditorApplication.isPlaying, shopFound = shop != null, open = shop?.IsOpen,
    category = shop?.CurrentCategory.ToString(), provider = provider?.GetType().Name, catalogError = shop?.CatalogError,
    serviceReady = service?.IsReady, loaded = service?.IsLoaded, economyReady = service?.CanUseLocalEconomy,
    economyStatus = service?.LocalEconomyStatus, supportsLocalLottery = service?.SupportsLocalLottery,
    commandInFlight = Field(service, "commandInFlight"), shopCommandsPending = Field(service, "shopCommandsPending"),
    localSaveSending = Field(service, "localSaveSending"), pendingLocalSave = Field(service, "pendingLocalSave") != null,
    localDirty = tracker?.IsDirty, loadoutPending = service?.IsLoadoutCommitPending, draft = service?.Data?.HasLoadoutDraft,
    stateReady = state?.ready, needsRecovery = state?.needsRecovery, stateNotice = state?.notice,
    stateHasRevision = !string.IsNullOrEmpty(state?.revision), controllerBusy = shop?.IsBusy,
    uncertain = Field(shop, "uncertain"), flags = new { previewing = Field(shop, "previewing"), executing = Field(shop, "executing"),
        recovering = Field(shop, "recovering"), acknowledging = Field(shop, "acknowledging"), settlingLottery = Field(shop, "settlingLottery") },
    receiptPresent = receipt != null, receiptKind = receipt?.kind.ToString(), pendingReceipt = state?.pendingResult != null,
    providerBusy = Field(provider, "busy"), providerPending = Field(provider, "pending") != null,
    providerStorageBlocked = Field(provider, "storageBlocked"), statusText = shop?.statusLabel?.text,
    products = state?.products?.Select(p => new { p.productId, p.available, p.hasPrice, p.remainingDaily, p.purchased, p.activePass,
        hasClaim = p.claimableRuby > 0, p.useTicket, hasLocalizedPrice = !string.IsNullOrEmpty(p.localizedPrice), p.notice,
        canAffordGold = service?.Data.Gold >= p.price, canAffordRuby = service?.Data.Ruby >= p.price }).ToArray(),
    buttons = shop?.content?.GetComponentsInChildren<DragonBreeder.Lobby.ShopProductCard>(true).Select(c => new {
        id = c.name, visible = c.gameObject.activeInHierarchy, interactable = c.buyButton != null && c.buyButton.interactable
    }).ToArray() };
System.IO.Directory.CreateDirectory("Docs/ShopMenu/20261113_LockDiagnosis");
System.IO.File.WriteAllText("Docs/ShopMenu/20261113_LockDiagnosis/runtime.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return result;
