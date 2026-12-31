using System;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ForgeSellPanel : MonoBehaviour
    {
        public EquipmentSelectionPopup inventory;
        public ForgeSellOperations operations;
        public CanvasGroup inventoryInteraction;
        public Button previousPage, nextPage, selectPage, clearSelection, sellButton;
        public TMP_Text pageLabel, countLabel, goldLabel, statusLabel;
        public bool confirmationAvailable;
        public UnityEvent confirmationRequested = new UnityEvent();

        private DragonBreederPlayerDataService service;
        private ForgeSellPreview preview;
        private int quoteVersion;
        private bool loadingQuote, executing;
        private string resultMessage, displayedFallbackStatus;
        private ForgeScreenController forge;
        private DragonBreederPlayerData Data => DragonBreederPlayerDataService.Instance?.Data;

        private void Awake()
        {
            forge = GetComponentInParent<ForgeScreenController>();
            if (previousPage != null) previousPage.onClick.AddListener(() => inventory.ChangeMultiPage(-1));
            if (nextPage != null) nextPage.onClick.AddListener(() => inventory.ChangeMultiPage(1));
            selectPage.onClick.AddListener(inventory.SelectMultiPage);
            clearSelection.onClick.AddListener(inventory.ClearMultiSelection);
            sellButton.onClick.AddListener(RequestSale);
            foreach (var text in GetComponentsInChildren<TMP_Text>(true))
                if (text.name == "SellGoldTitle") text.gameObject.SetActive(false);
            var goldIcon = GetComponentsInChildren<Image>(true).FirstOrDefault(image => image.name == "SellGoldIcon");
            if (goldIcon != null) UiIconSlot.ExistingImage(goldIcon, UiIconKey.Gold);
        }

        private void OnEnable()
        {
            service = DragonBreederPlayerDataService.Instance;
            if (service != null) service.DataChanged += OnSelectionChanged;
            inventory.MultiSelectionChanged += OnSelectionChanged;
            inventory.MultiViewChanged += RefreshPage;
            inventory.OpenForMultiSelect(Eligible);
            OnSelectionChanged();
        }

        private void OnDisable()
        {
            if (service != null) service.DataChanged -= OnSelectionChanged;
            service = null;
            inventory.MultiSelectionChanged -= OnSelectionChanged;
            inventory.MultiViewChanged -= RefreshPage;
            quoteVersion++;
            loadingQuote = false;
        }

        private bool Eligible(DragonBreederEquipment item) =>
            !ForgeEnchantPanel.IsProtected(Data, item) && !string.IsNullOrEmpty(item.instanceId) &&
            (forge == null || !forge.IsOwnedEquipmentBusy(item.instanceId, this));

        public bool HasRegisteredEquipment(string instanceId) =>
            inventory.IsEquipmentChecked(instanceId);

        public void ClearRegisteredSelections() => inventory.ClearMultiSelection();

        private void OnSelectionChanged()
        {
            if (!isActiveAndEnabled) return;
            preview = null;
            loadingQuote = false;
            resultMessage = null;
            int version = ++quoteVersion;
            ForgeSaleItem[] items = inventory.CheckedSaleItems;
            Refresh(items);
            if (items.Length == 0 || (operations == null && service == null) || executing) return;
            loadingQuote = true;
            Refresh(items);
            try
            {
                void ShowPreview(ForgeSellPreview result)
                {
                    if (this == null || !isActiveAndEnabled || version != quoteVersion) return;
                    loadingQuote = false;
                    preview = result;
                    Refresh();
                }
                if (operations != null)
                    operations.PreviewItems(items, ShowPreview);
                else
                    service.RequestInventorySale(items, null, result => ShowPreview(new ForgeSellPreview
                    {
                        canSell = result?.ok == true,
                        hasGold = result?.saleGold.HasValue == true,
                        totalGold = result?.saleGold ?? 0,
                        notice = SaleError(result)
                    }));
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                loadingQuote = false;
                resultMessage = "판매 금액을 확인할 수 없습니다.";
                Refresh();
            }
        }

        private bool CanSell(ForgeSaleItem[] items = null)
        {
            var current = DragonBreederPlayerDataService.Instance;
            if (executing || loadingQuote || preview == null || !preview.canSell ||
                !preview.hasGold || preview.totalGold < 0 || current == null || !current.IsReady ||
                current.IsLoadoutCommitPending || Data == null || Data.HasLoadoutDraft) return false;
            items = items ?? inventory.CheckedSaleItems;
            // The inventory's CanCheck already includes Eligible; validate each item once.
            return items.Length > 0 && inventory.IsSaleSelectionCurrent(items);
        }

        private void Refresh(ForgeSaleItem[] items = null)
        {
            items = items ?? inventory.CheckedSaleItems;
            int count = items.Length;
            UiIconSlot.Inline(countLabel, UiIconKey.SelectedQuantity, items.Sum(item => (long)item.quantity).ToString("N0"), "선택");
            goldLabel.text = count == 0 ? "0" : preview != null && preview.hasGold && preview.totalGold >= 0
                ? preview.totalGold.ToString("N0") : "—";
            string status = executing ? "판매 진행 중…" : resultMessage ??
                (loadingQuote ? "판매 금액 확인 중…" : count > 0 && operations == null && service == null
                    ? "판매 가격 정보를 제공하는 서비스가 연결되지 않았습니다." : preview?.notice ?? "");
            if (statusLabel != null) statusLabel.text = status;
            string messageStatus = !executing && resultMessage == null && !loadingQuote && count > 0 &&
                preview != null && preview.canSell && preview.hasGold && preview.totalGold >= 0
                ? "좋아요, 이 물건들로 골드를 마련해 볼까요?"
                : statusLabel == null && !string.IsNullOrEmpty(status) && resultMessage == null
                    ? "잠깐만요, 팔 수 있는 물건인지 먼저 살펴볼게요." : "";
            if (forge != null)
            {
                var message = forge.screen != null ? forge.screen.transform.Find("Message/MessageText")?.GetComponent<TMP_Text>() : null;
                if (!string.IsNullOrEmpty(messageStatus))
                {
                    LobbyPanelMessage.Set(forge.screen, messageStatus);
                    displayedFallbackStatus = messageStatus;
                }
                else if (!string.IsNullOrEmpty(displayedFallbackStatus))
                {
                    if (message != null && message.text == displayedFallbackStatus) LobbyPanelMessage.Reset(forge.screen);
                    displayedFallbackStatus = null;
                }
            }
            RefreshPage();
            var clearText = clearSelection.GetComponentInChildren<TMP_Text>(true);
            if (clearText != null) UiIconSlot.Button(clearSelection, clearText, UiIconKey.ClearSelection, "초기화");
            var sellText = sellButton.GetComponentInChildren<TMP_Text>(true);
            if (sellText != null) UiIconSlot.Button(sellButton, sellText, UiIconKey.Sell, "판매");
            clearSelection.interactable = !executing && count > 0;
            sellButton.interactable = CanSell(items);
            inventoryInteraction.interactable = !executing;
        }

        private void RefreshPage()
        {
            if (pageLabel != null) pageLabel.text = (inventory.MultiPageIndex + 1) + " / " + inventory.MultiPageCount;
            if (previousPage != null) previousPage.interactable = !executing && inventory.MultiPageIndex > 0;
            if (nextPage != null) nextPage.interactable = !executing && inventory.MultiPageIndex + 1 < inventory.MultiPageCount;
            selectPage.interactable = !executing && inventory.HasSelectableMultiPageItems;
            TMP_Text pageActionLabel = selectPage.GetComponentInChildren<TMP_Text>(true);
            if (pageActionLabel != null) UiIconSlot.Button(selectPage, pageActionLabel, inventory.IsMultiPageSelected ? UiIconKey.DeselectAll : UiIconKey.SelectAll, inventory.IsMultiPageSelected ? "해제" : "전체");
        }

        private void RequestSale()
        {
            if (!CanSell()) return;
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog != null && dialog.IsBusy) return;
            ExecuteConfirmed();
        }

        // Hook up user-authored type buttons without adding or moving any UI.
        public void SetItemType(int type) => inventory.SetSaleItemType(type);

        public void ExecuteConfirmed() => ExecuteConfirmed(result => OperationDialog.ShowResult(this, result));

        private void ExecuteConfirmed(Action<OperationDialogResult> finished)
        {
            if (!CanSell()) { finished(OperationDialogResult.Unavailable("판매할 대상 또는 보유 정보가 변경되었습니다.")); return; }
            ForgeSaleItem[] items = inventory.CheckedSaleItems;
            string[] ids = Array.ConvertAll(Array.FindAll(items, item => item.kind == ForgeSaleItemType.Equipment), item => item.instanceId);
            if (forge != null && !forge.TryBeginEquipmentOperation(this, ids))
            { finished(OperationDialogResult.Unavailable("다른 작업에서 사용 중인 아이템입니다.")); return; }
            executing = true;
            Refresh();
            void ShowResult(ForgeSellResult result)
            {
                if (this == null || !executing) return;
                executing = false;
                if (forge != null) forge.EndEquipmentOperation(this);
                if (result != null && result.ok) inventory.ClearMultiSelection();
                OnSelectionChanged();
                resultMessage = result?.ok == true ? "선택한 아이템을 판매했습니다." : result?.message ?? "판매 결과를 확인할 수 없습니다.";
                if (isActiveAndEnabled) Refresh();
                finished(new OperationDialogResult { title = "판매 결과", success = result != null && result.ok,
                    messageText = result?.ok == true ? "잘 받았어요! 골드는 챙겨 두세요." : null, details = resultMessage });
            }

            try
            {
                using (CurrencyFlow.Use(sellButton))
                {
                    if (operations != null)
                        operations.ExecuteItems(items, ShowResult);
                    else
                        service.RequestInventorySale(items, preview.totalGold, result =>
                            ShowResult(new ForgeSellResult { ok = result?.ok == true, message = SaleError(result) }));
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                executing = false;
                if (forge != null) forge.EndEquipmentOperation(this);
                resultMessage = "판매를 처리할 수 없습니다.";
                Refresh();
                finished(OperationDialogResult.Unavailable("판매 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."));
            }
        }

        private static string SaleError(DragonBreederCommandResult result)
        {
            if (result?.ok == true) return "";
            if (result?.code == "COMMAND_UNAVAILABLE")
                return "현재 서버에 판매 기능이 아직 적용되지 않았습니다.";
            return string.IsNullOrEmpty(result?.message) ? "판매 정보를 확인할 수 없습니다." : result.message;
        }
    }
}
