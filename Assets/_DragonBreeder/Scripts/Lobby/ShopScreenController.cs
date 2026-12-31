using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DragonBreeder.Lobby
{
    [DefaultExecutionOrder(300)]
    public sealed class ShopScreenController : MonoBehaviour
    {
        public GameObject screen, shopBackground, currencySwitch, infoRow;
        public GameObject[] contextRoots;
        public ShopCatalog catalog;
        public ShopProductCard cardPrefab;
        public RectTransform content;
        public ScrollRect scroll;
        public Button[] tabs;
        public Button goldTab, rubyTab, refreshButton, infoButton;
        public TMP_Text statusLabel, sectionLabel;
        public Image[] tabImages;
        public Sprite tabSprite, selectedTabSprite, goldIcon, rubyIcon;
        public ShopReceiptView receiptView;
        private readonly Dictionary<string, ShopProductCard> cards = new Dictionary<string, ShopProductCard>();
        private readonly List<ContextGroup> context = new List<ContextGroup>();
        private sealed class ContextGroup { public CanvasGroup group; public float alpha; public bool interactable, raycasts, added; }
        private DragonBreederPlayerDataService service;
        private ShopOperations provider;
        private bool previewing, executing, recovering, acknowledging, uncertain, settlingLottery;
        private int quoteVersion;
        private string requestId, operationNotice;
        private ShopPurchaseResult receipt;
        private ShopCatalog runtimeCatalog;
        public string CatalogError { get; private set; }
        public ShopCategory CurrentCategory { get; private set; }
        public bool RubyPage { get; private set; }
        public bool IsBusy => previewing || executing || recovering || acknowledging || settlingLottery;
        public bool HasPendingReceipt => receipt != null;
        private bool HasPendingLottery => receipt?.kind == ShopResultKind.Lottery || State?.pendingResult?.kind == ShopResultKind.Lottery;
        public bool IsOpen => screen != null && screen.activeSelf;
        private ShopOperations Operations => GetComponent<ShopOperations>();
        private ShopState State => provider != null ? provider.Snapshot : null;
        private bool Ready(ShopState snapshot) => string.IsNullOrEmpty(CatalogError) && service?.IsReady == true &&
            !service.IsLoadoutCommitPending && !service.Data.HasLoadoutDraft && snapshot?.ready == true &&
            !string.IsNullOrEmpty(snapshot.revision) && !snapshot.needsRecovery && !uncertain;

        private void Awake()
        {
            runtimeCatalog = ShopItemTable.CreateRuntimeCatalog(catalog, out string catalogError);
            catalog = runtimeCatalog; CatalogError = catalogError;
            if (!string.IsNullOrEmpty(CatalogError)) Debug.LogError(CatalogError, this);
            screen.SetActive(false); shopBackground.SetActive(false); receiptView.gameObject.SetActive(false);
            for (int i = 0; i < tabs.Length; i++) { int index = i; tabs[i].onClick.AddListener(() => SelectCategory((ShopCategory)index)); }
            goldTab.onClick.AddListener(() => SelectCurrency(false)); rubyTab.onClick.AddListener(() => SelectCurrency(true));
            refreshButton.onClick.AddListener(RecoverPending);
            if (infoRow != null) infoRow.SetActive(false);
            if (infoButton != null) infoButton.gameObject.SetActive(false);
            screen.transform.Find("Close").GetComponent<Button>().onClick.AddListener(Close);
            receiptView.CloseRequested = () => AcknowledgeReceipt(false);
            receiptView.AgainRequested = () => AcknowledgeReceipt(true);
            receiptView.DismissRequested = DeferReceipt;
            receiptView.LotteryRevealRequested = SettleLottery;
            foreach (var card in content.GetComponentsInChildren<ShopProductCard>(true)) BindCard(card.name, card, true);
        }
        private void Start()
        {
            foreach (var b in GetComponentsInChildren<Button>(true)) if (b.name == "Btn_Shop") b.onClick.AddListener(Open);
            transform.Find("Header/Currencies/Img_Gold/Shop_GoldShortcut")?.GetComponent<Button>().onClick.AddListener(OpenGold);
            transform.Find("Header/Currencies/Img_Ruby/Shop_RubyShortcut")?.GetComponent<Button>().onClick.AddListener(OpenRuby);
            foreach (string name in new[] { "Character", "Forge", "Nest", "Quest", "Research", "Bestiary" })
                transform.Find("BottomNavigation/HitboxContainer/Btn_" + name)?.GetComponent<Button>().onClick.AddListener(Close);
        }
        private void OnEnable() { service = DragonBreederPlayerDataService.Instance; if (service != null) service.DataChanged += Refresh; Subscribe(); }
        private void OnDisable() { if (service != null) service.DataChanged -= Refresh; if (provider != null) provider.Changed -= Refresh; provider = null; RestoreContext(); }
        private void OnDestroy() { if (runtimeCatalog != null) Destroy(runtimeCatalog); }
        private void Subscribe()
        {
            var next = Operations;
            bool allowProduction = true;
#if UNITY_EDITOR
            allowProduction = !DragonBreeder.Testing.OfflineUiSession.Enabled;
#endif
            if (next == null && allowProduction && Application.isPlaying) next = gameObject.AddComponent<PlayFabShopOperations>();
            if (ReferenceEquals(provider, next)) return;
            if (provider != null) provider.Changed -= Refresh; provider = next;
            if (provider != null) provider.Changed += Refresh;
        }
        private void Update()
        {
            if (!screen.activeInHierarchy) return;
#if ENABLE_INPUT_SYSTEM
            bool back = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
#else
            bool back = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (back && !IsBusy) { if (receiptView.gameObject.activeSelf) DeferReceipt(); else Close(); }
        }
        private void BindCard(string id, ShopProductCard card, bool authored = false)
        {
            if (cards.ContainsKey(id)) return;
            var product = catalog.products.FirstOrDefault(p => p.id == id);
            if (product == null) return;
            // Existing scene cards own their artwork. Only the runtime catalog is updated,
            // so later refreshes and chest opening also use the saved card's icon.
            if (authored && card.icon != null) product.icon = card.icon.sprite;
            cards.Add(id, card); card.buyButton.onClick.AddListener(() => RequestPurchase(id));
        }
        public void Open() => OpenPage(ShopCategory.Chest, RubyPage);
        public void OpenGold() => OpenPage(ShopCategory.Currency, false);
        public void OpenRuby() => OpenPage(ShopCategory.Currency, true);
        private void OpenPage(ShopCategory category, bool ruby)
        {
            if (IsBusy) return;
            if (!screen.activeSelf)
            {
                LobbyPanelMessage.Reset(screen);
                foreach (var root in contextRoots)
                {
                    if (root == null) continue; var group = root.GetComponent<CanvasGroup>(); bool added = group == null;
                    if (added) group = root.AddComponent<CanvasGroup>();
                    context.Add(new ContextGroup { group = group, added = added, alpha = group.alpha, interactable = group.interactable, raycasts = group.blocksRaycasts });
                    group.alpha = 0; group.interactable = false; group.blocksRaycasts = false;
                }
                screen.SetActive(true); shopBackground.SetActive(true);
            }
            Subscribe(); RubyPage = ruby; SelectCategory(category);
            provider?.RefreshState();
            Refresh();
            if (receipt != null) ShowReceipt();
        }
        public void Close()
        {
            if (executing || recovering || acknowledging || settlingLottery || !screen.activeSelf || HasPendingLottery) return;
            ++quoteVersion; previewing = false;
            DragonBreederPlayerDataService.Instance?.FlushLocalChanges(menu: MenuUiKey.Shop);
            receiptView.Hide(); screen.SetActive(false); shopBackground.SetActive(false); RestoreContext();
        }
        private void RestoreContext()
        {
            foreach (var saved in context)
            {
                if (saved.group == null) continue;
                saved.group.alpha = saved.alpha; saved.group.interactable = saved.interactable; saved.group.blocksRaycasts = saved.raycasts;
            }
            context.Clear();
        }
        public void SelectCategory(ShopCategory category)
        {
            if (executing || acknowledging) return;
            operationNotice = null;
            if (category != CurrentCategory) LobbyPanelMessage.Reset(screen);
            CurrentCategory = category; ++quoteVersion; previewing = false; Refresh(); scroll.verticalNormalizedPosition = 1;
            if (category == ShopCategory.Currency)
                LobbyPanelMessage.Set(screen, RubyPage ? "루비가 필요해요? 여기서 천천히 골라 봐요." : "골드가 필요해요? 어떤 게 좋을지 둘러봐요.");
            else if (!ProbabilityPage)
                LobbyPanelMessage.Set(screen, "이쪽에도 눈여겨볼 물건이 있어요. 천천히 둘러봐요!");
        }
        private bool ProbabilityPage => CurrentCategory == ShopCategory.Chest || CurrentCategory == ShopCategory.Lottery;
        public const string ShopGreeting = "어서 와요! 오늘은 어떤 행운이 기다리고 있을까요?";
        private void RefreshProbabilityMessage()
        {
            if (ProbabilityPage) LobbyPanelMessage.Reset(screen);
        }
        private void ShowOperationNotice(string details, string speech = null)
        {
            operationNotice = details;
            statusLabel.text = details ?? "";
            if (!ProbabilityPage)
                LobbyPanelMessage.Set(screen, speech ?? "앗, 거래 내역부터 확인해 볼까요?");
        }
        public void SelectCurrency(bool ruby) { RubyPage = ruby; SelectCategory(ShopCategory.Currency); }
        private ShopProduct Product(string id) => catalog.products.FirstOrDefault(p => p.id == id);
        private static ShopProductState ProductState(ShopState snapshot, string id) =>
            snapshot?.products?.FirstOrDefault(p => p.productId == id);
        private bool Visible(ShopProduct p) => p != null && p.category == CurrentCategory && (p.category != ShopCategory.Currency || p.rubyPage == RubyPage);
        private bool CanBuy(ShopProduct p, bool ignoreReceipt = false)
        {
            var snapshot = State;
            return CanBuy(p, ProductState(snapshot, p?.id), snapshot, ignoreReceipt);
        }

        private bool CanBuy(ShopProduct p, ShopProductState state, ShopState snapshot, bool ignoreReceipt = false)
        {
            if (!Ready(snapshot) || IsBusy || !ignoreReceipt && (receipt != null || snapshot.pendingResult != null) || p == null || state?.available != true || !state.hasPrice || state.price < 0 || p.oneTime && state.purchased && state.claimableRuby <= 0 || state.activePass && state.claimableRuby <= 0 || state.remainingDaily == 0) return false;
            if (state.claimableRuby > 0 || state.useTicket) return true;
            return p.priceCurrency switch
            {
                ShopCurrency.Gold => service.Data.Gold >= state.price,
                ShopCurrency.Ruby => service.Data.Ruby >= state.price,
                ShopCurrency.Cash => !string.IsNullOrEmpty(state.localizedPrice),
                ShopCurrency.Advertisement => state.remainingDaily > 0,
                _ => false
            };
        }
        public void Refresh()
        {
            if (screen == null || !screen.activeSelf) return;
            Subscribe();
            var snapshot = State;
            currencySwitch.SetActive(CurrentCategory == ShopCategory.Currency);
            if (infoRow != null) infoRow.SetActive(false);
            if (infoButton != null) infoButton.gameObject.SetActive(false);
            if (receipt == null && !IsBusy && snapshot?.pendingResult?.success == true)
            {
                var pending = snapshot.pendingResult;
                if (ValidReceipt(pending)) {
                    receipt = pending;
                    if (receipt.kind != ShopResultKind.Lottery) ShowReceipt(snapshot);
                }
                else uncertain = true;
            }
            // Restore any unfinished ticket, including one recovered after force quit.
            if (receipt?.kind == ShopResultKind.Lottery && !IsBusy) ShowReceipt(snapshot);
            for (int i = 0; i < tabs.Length; i++) AuthoredGraphicStates.Apply(tabImages[i], i == (int)CurrentCategory ? "Selected" : null);
            AuthoredGraphicStates.Apply(goldTab.GetComponent<Image>(), !RubyPage ? "Selected" : null);
            AuthoredGraphicStates.Apply(rubyTab.GetComponent<Image>(), RubyPage ? "Selected" : null);
            var guaranteed = catalog.products.FirstOrDefault(p => p.category == ShopCategory.Chest && p.guaranteedMinCount > 0);
            sectionLabel.text = CurrentCategory switch { ShopCategory.Chest => guaranteed == null ? "만물상자를 열어 보세요." :
                guaranteed.drawCount + "회 · " + guaranteed.guaranteedMinGrade + "등급 이상 " + guaranteed.guaranteedMinCount + "개 확정!",
                ShopCategory.Lottery => "복권을 긁어 행운을 확인하세요.", ShopCategory.Currency => RubyPage ? "루비 구매" : "골드 구매", _ => "특별 상품" };
            foreach (var card in content.GetComponentsInChildren<ShopProductCard>(true))
                if (card.gameObject.activeSelf && (!cards.TryGetValue(card.name, out var bound) || bound != card))
                    card.gameObject.SetActive(false);
            bool hasAvailableLottery = false, hasAffordableLottery = false;
            foreach (var product in catalog.products)
            {
                if (!cards.TryGetValue(product.id, out var card)) { card = Instantiate(cardPrefab, content); card.name = product.id; BindCard(product.id, card); }
                bool visible = Visible(product);
                if (card.gameObject.activeSelf != visible) card.gameObject.SetActive(visible);
                if (!visible) continue;
                var state = ProductState(snapshot, product.id);
                card.Render(product, state, goldIcon, rubyIcon, CanBuy(product, state, snapshot));
                if (CurrentCategory == ShopCategory.Lottery && state?.available == true)
                {
                    hasAvailableLottery = true;
                    hasAffordableLottery |= service?.Data?.Gold >= state.price;
                }
            }
            statusLabel.text = !string.IsNullOrEmpty(CatalogError) ? "상점 상품 정보를 불러오지 못했습니다." : executing ? "구매 결과를 확인하고 있습니다…" : recovering ? "거래 상태를 확인하고 있습니다…" :
                !string.IsNullOrEmpty(operationNotice) ? operationNotice : receipt != null ? "미확인 결과가 있습니다." :
                uncertain || snapshot?.needsRecovery == true ? (!string.IsNullOrEmpty(snapshot?.notice) ? snapshot.notice : "거래 상태를 확인한 뒤 다시 이용해 주세요.") : provider == null ? "상점 구매 서비스가 연결되지 않았습니다." :
                service?.IsReady != true ? "계정 데이터 저장·복구를 기다리고 있습니다." :
                service.IsLoadoutCommitPending ? "장착 정보를 저장하고 있습니다." : service.Data.HasLoadoutDraft ? "변경한 장착 정보를 저장하거나 취소한 뒤 이용해 주세요." :
                snapshot?.ready != true ? (!string.IsNullOrEmpty(snapshot?.notice) ? snapshot.notice : "상품 정보를 준비 중입니다.") :
                hasAvailableLottery && !hasAffordableLottery ? "복권 구매에 필요한 골드가 부족합니다." : "";
            refreshButton.interactable = provider != null && !IsBusy;
            refreshButton.GetComponentInChildren<TMP_Text>().text = receipt != null ? "결과 확인" : "상태 확인";
            RefreshProbabilityMessage();
        }
        private bool QuoteMatches(ShopProduct p, ShopQuote q)
        {
            var snapshot = State;
            var state = ProductState(snapshot, p.id);
            return q != null && q.canExecute && !string.IsNullOrEmpty(q.quoteId) && q.revision == snapshot?.revision && q.currency == (state?.claimableRuby > 0 || state?.useTicket == true ? ShopCurrency.Gold : p.priceCurrency) &&
                state?.hasPrice == true && q.price == state.price && q.price >= 0 && (p.priceCurrency != ShopCurrency.Cash || q.localizedPrice == state.localizedPrice);
        }
        public void RequestPurchase(string id)
        {
            var product = Product(id); if (!screen.activeInHierarchy || !Visible(product) || !CanBuy(product)) return;
            operationNotice = null;
            var currencyOrigin = cards.TryGetValue(id, out var currencyCard) ? CurrencyFlow.Capture(currencyCard.buyButton) : CurrencyFlow.CaptureSelected();
            int token = ++quoteVersion; var operations = provider; previewing = true; Refresh(); bool delivered = false;
            try { operations.Preview(id, quote =>
            {
                if (this == null || delivered || token != quoteVersion) return; delivered = true; previewing = false; Refresh();
                if (operations != provider || !QuoteMatches(product, quote) || !CanBuy(product)) return;
                if (product.rewardType == ShopRewardType.Lottery) {
                    using (CurrencyFlow.Use(currencyOrigin))
                        ExecutePurchase(product, quote.quoteId, operations, null, result => {
                            if (!result.success) ShowOperationNotice(result.details);
                        });
                    return;
                }
                string revision = quote.revision, quoteId = quote.quoteId; long price = quote.price; string localized = quote.localizedPrice;
                var state = ProductState(State, id);
                bool claim = state?.claimableRuby > 0, ticket = state?.useTicket == true;
                var dialog = OperationDialog.GetOrCreate(this); if (dialog == null) return;
                dialog.TryShowConfirmation(this, new OperationDialogRequest
                {
                    currencyOrigin = currencyOrigin,
                    title = "구매 확인", details = product.displayName + "\n" + product.description + "\n" + quote.details,
                    consumption = claim ? "해금된 패스 루비 수령" : ticket ? "11회 이용권 1장" : product.priceCurrency == ShopCurrency.Cash ? localized : product.priceCurrency == ShopCurrency.Advertisement ? "광고 완료 또는 광고 제거 패스 확인 후 보상이 지급됩니다." :
                        (product.priceCurrency == ShopCurrency.Gold ? "골드 " : "루비 ") + price.ToString("N0"),
                    confirmLabel = claim ? "수령" : ticket ? "이용권 사용" : product.priceCurrency == ShopCurrency.Advertisement ? "계속" : "구매",
                    processingTitle = IsCurrencyPurchase(product) ? "구매 처리 중" : null,
                    canConfirm = () => screen.activeInHierarchy && token == quoteVersion && provider == operations && CanBuy(product) && QuoteMatches(product, quote) &&
                        quote.revision == revision && quote.quoteId == quoteId && quote.price == price && quote.localizedPrice == localized,
                    execute = done => ExecutePurchase(product, quoteId, operations, dialog, done)
                });
            }); }
            catch (Exception error) { Debug.LogException(error, this); if (token == quoteVersion) { previewing = false; Refresh(); } }
        }
        private void ExecutePurchase(ShopProduct product, string quoteId, ShopOperations operations, OperationDialog dialog, Action<OperationDialogResult> done)
        {
            executing = true; requestId = Guid.NewGuid().ToString("N"); Refresh(); bool completed = false;
            Action<ShopPurchaseResult> finish = result =>
            {
                if (completed) return; completed = true; if (this == null) return;
                if (IsCurrencyPurchase(product)) { CompleteCurrencyPurchase(product, result, operations, done); return; }
                executing = false; uncertain = result == null || result.needsRecovery;
                bool valid = result?.success == true && ValidReceipt(result) && result.productId == product.id;
                if (result?.success == true && !valid) uncertain = true;
                done(new OperationDialogResult { title = valid ? "구매 완료" : "구매 결과 확인", success = valid, details = result?.message ?? "결과를 확인하지 못했습니다. 거래 상태를 확인해 주세요." });
                if (valid) { PresentReceipt(result); } else Refresh();
            };
            try {
                if (IsCurrencyPurchase(product)) operations.ExecuteCurrency(product.id, quoteId, requestId, finish);
                else operations.Execute(product.id, quoteId, requestId, finish);
            }
            catch (Exception error) { Debug.LogException(error, this); finish(new ShopPurchaseResult { needsRecovery = true, message = "구매 상태를 확인해 주세요." }); }
        }
        private static bool IsCurrencyPurchase(ShopProduct product) =>
            product != null && product.rewardType != ShopRewardType.Draw && product.rewardType != ShopRewardType.Lottery;

        private static string CurrencyPurchaseMessage(ShopPurchaseResult result)
        {
            var lines = new List<string> { result.message ?? "구매가 완료되었습니다." };
            foreach (var reward in result.rewards ?? Array.Empty<ShopReward>())
                if (reward != null) lines.Add(reward.name + " × " + reward.quantity.ToString("N0"));
            return string.Join("\n", lines);
        }

        private void CompleteCurrencyPurchase(ShopProduct product, ShopPurchaseResult result, ShopOperations operations, Action<OperationDialogResult> done)
        {
            bool valid = result?.success == true && ValidReceipt(result) && result.productId == product.id;
            if (!valid) { FinishCurrencyPurchase(result, false, done); return; }
            // Acknowledgment only marks an already-issued result as seen. Keep it
            // inside the original processing presentation, never a second loading cycle.
            acknowledging = true;
            bool delivered = false;
            Action<bool> acknowledged = ok => {
                if (delivered || this == null) return; delivered = true;
                acknowledging = false;
                receipt = ok ? null : result;
                if (ok) requestId = null;
                if (receiptView != null) receiptView.Hide();
                FinishCurrencyPurchase(result, true, done);
            };
            try { operations.Acknowledge(result.transactionId, acknowledged); }
            catch (Exception error) { Debug.LogException(error, this); acknowledged(false); }
        }

        private void FinishCurrencyPurchase(ShopPurchaseResult result, bool valid, Action<OperationDialogResult> done)
        {
            executing = false;
            uncertain = !valid && (result == null || result.needsRecovery || result.success);
            string message = valid ? CurrencyPurchaseMessage(result) : result?.success == true ? "구매 응답이 요청과 일치하지 않습니다. 거래 상태를 확인해 주세요." : result?.message ?? "구매 결과를 확인하지 못했습니다.";
            string speech = valid ? "잘 챙겨드렸어요. 필요한 데 쓰세요!" : uncertain
                ? "잠깐만요, 거래가 어떻게 됐는지 먼저 확인해 봐요." : "앗, 이번엔 구매를 마치지 못했어요.";
            ShowOperationNotice(message, speech);
            done(new OperationDialogResult { success = valid,
                title = valid ? "구매 완료" : uncertain ? "구매 결과 확인" : "구매 실패", messageText = speech, details = message });
            Refresh();
        }
        private bool ValidReceipt(ShopPurchaseResult result)
        {
            var p = result == null ? null : Product(result.productId);
            if (p == null || string.IsNullOrEmpty(result.transactionId) || !result.success) return false;
            if (p.category == ShopCategory.Lottery) return result.kind == ShopResultKind.Lottery && result.lotteryGold >= 0 && result.lotteryRank >= 1 && result.lotteryRank <= 4;
            if (result.kind == ShopResultKind.Lottery) return false;
            if (p.category == ShopCategory.Chest && (result.kind != ShopResultKind.Chest || result.rewards?.Length != p.drawCount)) return false;
            if (p.guaranteedMinCount > 0 && (result.rewards ?? Array.Empty<ShopReward>()).Count(r => r != null && Array.IndexOf(new[]{"D","C","B","A","S"}, r.grade) >= Array.IndexOf(new[]{"D","C","B","A","S"}, p.guaranteedMinGrade)) < p.guaranteedMinCount) return false;
            return result.rewards != null && result.rewards.Length <= 11 && result.rewards.All(r => r != null && r.quantity > 0 && !string.IsNullOrEmpty(r.name));
        }
        private void SettleLottery()
        {
            if (settlingLottery || receipt?.kind != ShopResultKind.Lottery || provider == null) return;
            var current = receipt; var operations = provider; settlingLottery = true; bool delivered = false;
            Action<ShopLotteryRevealResult> finish = result => {
                if (this == null || delivered) return; delivered = true; settlingLottery = false;
                if (operations != provider || receipt != current) return;
                bool valid = result?.success == true && ValidReceipt(result.result) && result.result.transactionId == current.transactionId &&
                    result.result.lotteryRevealed && !result.result.lotteryPayoutPending;
                if (!valid) result = new ShopLotteryRevealResult { message = result?.message ?? "당첨금을 확인하지 못했습니다. 다시 확인해 주세요." };
                else receipt = result.result;
                receiptView.CompleteLotteryReveal(result, CanBuy(Product(current.productId), true));
                if (valid && result.newlyPaid && result.result.lotteryGold > result.result.purchaseGold)
                    ForgeResultFeedback.PlayFor(this, receiptView.transform, true, receiptView.GetComponent<Canvas>().sortingOrder + 1);
                Refresh();
            };
            try { using (CurrencyFlow.Use(receiptView.lotteryPanel.transform)) operations.RevealLottery(current.transactionId, finish); }
            catch (Exception error) { Debug.LogException(error, this); finish(new ShopLotteryRevealResult { message = "당첨금을 다시 확인해 주세요." }); }
        }
        private void PresentReceipt(ShopPurchaseResult result)
        { if (!ValidReceipt(result)) { uncertain = true; Refresh(); return; } receipt = result; uncertain = false; ShowReceipt(); Refresh(); }
        private void ShowReceipt() => ShowReceipt(State);
        private void ShowReceipt(ShopState snapshot)
        {
            if (receipt == null) return;
            if (IsCurrencyPurchase(Product(receipt.productId))) {
                ShowOperationNotice(CurrencyPurchaseMessage(receipt), "여기 준비해 뒀어요. 받은 내역을 살펴봐요!");
                return;
            }
            if (receipt.kind == ShopResultKind.Lottery || receipt.kind == ShopResultKind.Chest)
            {
                if (!receiptView.gameObject.activeSelf)
                {
                    var product = Product(receipt.productId);
                    receiptView.Show(receipt, product?.icon, CanBuy(product, ProductState(snapshot, receipt.productId), snapshot, true));
                }
                if (receipt.kind == ShopResultKind.Lottery) RefreshProbabilityMessage();
                return;
            }
            ShowOperationNotice(CurrencyPurchaseMessage(receipt) + "\n상태 확인 버튼으로 결과를 확인해 주세요.",
                "여기 준비해 뒀어요. 받은 내역을 살펴봐요!");
        }
        public void DeferReceipt()
        {
            if (HasPendingLottery) return;
            receiptView.Hide(); Refresh();
        }
        public void AcknowledgeReceipt(bool again)
        {
            if (receipt == null || acknowledging || provider == null) return;
            if (receipt.kind == ShopResultKind.Lottery && !receiptView.CanAcknowledge) return;
            var current = receipt; var operations = provider; string productId = receipt.productId; acknowledging = true; receiptView.SetAcknowledging(true);
            var loading = operations.RequiresServerAcknowledgment(current.transactionId) ? MenuUiRegistry.For(this)?.loading : null;
            loading?.Show(); bool completed = false;
            try { operations.Acknowledge(current.transactionId, ok =>
            {
                if (completed || this == null) return; completed = true; acknowledging = false; loading?.Hide();
                if (ok && receipt == current) { receipt = null; operationNotice = null; receiptView.Hide(); requestId = null; Refresh(); if (again) RequestPurchase(productId); }
                else { receiptView.SetAcknowledging(false); ShowOperationNotice("확인 상태를 저장하지 못했습니다. 상태 확인 버튼으로 다시 시도해 주세요."); Refresh(); }
            }); }
            catch (Exception error) { Debug.LogException(error, this); acknowledging = false; loading?.Hide(); receiptView.SetAcknowledging(false); ShowOperationNotice("확인 상태를 저장하지 못했습니다. 상태 확인 버튼으로 다시 시도해 주세요."); }
        }
        public void RecoverPending()
        {
            if (IsBusy || provider == null) return;
            if (receipt != null) { if (receipt.kind == ShopResultKind.Lottery) ShowReceipt(); else AcknowledgeReceipt(false); return; }
            var operations = provider; recovering = true; Refresh(); bool completed = false;
            try { operations.RecoverPending(requestId, result =>
            {
                if (completed || this == null) return; completed = true; recovering = false;
                if (operations != provider || result?.resolved != true) { uncertain = true; Refresh(); return; }
                uncertain = false; operationNotice = null;
                if (result.result?.success == false) { requestId = null; ShowOperationNotice(result.message ?? result.result.message); Refresh(); }
                else if (result.result != null) PresentReceipt(result.result);
                else { requestId = null; Refresh(); }
            }); }
            catch (Exception error) { Debug.LogException(error, this); recovering = false; uncertain = true; Refresh(); }
        }
    }
}
