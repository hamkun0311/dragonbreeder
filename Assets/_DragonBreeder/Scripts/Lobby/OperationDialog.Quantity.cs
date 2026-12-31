using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed partial class OperationDialog
    {
        [SerializeField] private GameObject quantityRoot;
        [SerializeField] private TMP_InputField quantityInput;
        [SerializeField] private TMP_Text quantityStockLabel;
        [SerializeField] private Button quantityMinus, quantityPlus, quantityMax, quantityClear;
        private bool quantitySelection, quantityInputValid, quantityScrollWasActive;
        private int quantityValue, quantityStock;
        private Func<int> quantityCurrentStock;
        private Action<int> quantitySelected;

        // Selection only: this never sells items or spends/awards currency.
        public bool TryShowQuantitySelection(Component context, string heading, int initial,
            Func<int> currentStock, Action<int> selected, bool isEgg = false, Sprite itemSprite = null)
        {
            if (context == null || currentStock == null || selected == null || IsBusy) return false;
            int stock = Mathf.Max(0, currentStock()); if (stock == 0) return false;
            if (!TryShowConfirmation(context, new OperationDialogRequest {
                title = "판매 수량", confirmLabel = "선택",
                canConfirm = () => quantitySelection && quantityInputValid && quantityStock > 0,
                execute = _ => { } })) return false;
            UseLayout(1);
            titleLabel.text = "판매 수량";
            confirmButton.gameObject.SetActive(true); cancelButton.gameObject.SetActive(true);
            EnsureQuantityControls();
            if (quantityRoot == null) { Close(); return false; }
            quantitySelection = true; quantityCurrentStock = currentStock; quantitySelected = selected; quantityStock = stock;
            quantityScrollWasActive = scroll != null && scroll.gameObject.activeSelf;
            if (scroll != null) scroll.gameObject.SetActive(false);
            quantityRoot.SetActive(true);
            UiIconSlot.InlineItem(stateLabel, itemSprite, heading);
            quantityInput.SetTextWithoutNotify(Mathf.Clamp(initial, 0, stock).ToString());
            RefreshQuantitySelection(); return true;
        }

        private void RefreshQuantitySelection()
        {
            if (!quantitySelection) return;
            int stock = Mathf.Max(0, quantityCurrentStock());
            // A falling stock may reduce the pending choice. New stock never
            // silently increases the user's chosen quantity.
            if (stock < quantityStock && int.TryParse(quantityInput.text, out int previous) && previous > stock && previous <= quantityStock)
                quantityInput.SetTextWithoutNotify(stock.ToString());
            quantityStock = stock;
            quantityInputValid = int.TryParse(quantityInput.text, out quantityValue) && quantityValue >= 0 && quantityValue <= stock;
            UiIconSlot.Inline(quantityStockLabel, UiIconKey.Inventory, stock.ToString("N0"), "보유");
            confirmButton.interactable = IsValid();
            confirmLabel.text = quantityInputValid && quantityValue == 0 ? "선택 해제" : "선택";
            UiIconSlot.Button(confirmButton, confirmLabel, UiIconKey.Confirm, "선택");
            UiIconSlot.Button(cancelButton, cancelLabel, UiIconKey.Cancel, "취소");
            quantityInput.interactable = stock > 0;
            quantityMinus.interactable = stock > 0 && (!quantityInputValid || quantityValue > 0);
            quantityPlus.interactable = stock > 0 && (!quantityInputValid || quantityValue < stock);
            quantityMax.interactable = stock > 0; quantityClear.interactable = stock > 0;
            noticeLabel.text = stock == 0 ? "보유 수량 없음" :
                !quantityInputValid ? "0 ~ " + stock.ToString("N0") : quantityValue == 0 ? "선택 해제" : "";
        }

        private void ChangeQuantity(long value)
        {
            if (!quantitySelection) return;
            int stock = Mathf.Max(0, quantityCurrentStock());
            quantityInput.text = Math.Max(0L, Math.Min(stock, value)).ToString();
            RefreshQuantitySelection();
        }
        private void ConfirmQuantitySelection()
        {
            int value = quantityValue; var selected = quantitySelected;
            Close(); selected(value);
        }
        private void HideQuantitySelection()
        {
            if (quantityRoot != null) quantityRoot.SetActive(false);
            if (!quantitySelection) return;
            UiIconSlot.Clear(confirmButton.gameObject); UiIconSlot.Clear(cancelButton.gameObject); UiIconSlot.Clear(stateLabel.gameObject);
            if (scroll != null) scroll.gameObject.SetActive(quantityScrollWasActive);
            quantitySelection = false; quantityCurrentStock = null; quantitySelected = null;
        }

        private void EnsureQuantityControls()
        {
            if (quantityRoot != null) return;
#if UNITY_EDITOR
            if (Application.isPlaying) return;
            quantityRoot = QuantityRect(titleLabel.transform.parent, "QuantitySelection", 0, -15, 740, 340).gameObject;
            quantityStockLabel = QuantityLabel(quantityRoot.transform, "Owned", "", 0, 125, 700, 55, 30, detailsLabel.color);
            var inputRect = QuantityRect(quantityRoot.transform, "QuantityInput", 0, 15, 300, 90);
            var inputImage = inputRect.gameObject.AddComponent<Image>(); ApplyQuantityButtonImage(inputImage);
            var viewport = QuantityRect(inputRect, "Viewport", 0, 0, 270, 74); viewport.gameObject.AddComponent<RectMask2D>();
            var text = QuantityLabel(viewport, "Value", "", 0, 0, 270, 74, 42, Color.white);
            quantityInput = inputRect.gameObject.AddComponent<TMP_InputField>();
            quantityInput.targetGraphic = inputImage; quantityInput.textViewport = viewport; quantityInput.textComponent = text;
            quantityInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            quantityInput.lineType = TMP_InputField.LineType.SingleLine; quantityInput.characterLimit = 10;
            quantityInput.customCaretColor = true; quantityInput.caretColor = Color.white;
            
            quantityMinus = QuantityButton("Minus", "−", -240, 15, 110, 90, () => ChangeQuantity((long)quantityValue - 1));
            quantityPlus = QuantityButton("Plus", "+", 240, 15, 110, 90, () => ChangeQuantity((long)quantityValue + 1));
            quantityClear = QuantityButton("Clear", "선택 해제", -150, -110, 270, 74, () => ChangeQuantity(0));
            quantityMax = QuantityButton("Max", "최대", 150, -110, 270, 74, () => ChangeQuantity(quantityCurrentStock()));
            BindQuantityControls();
            UiIconSlot.Button(quantityMinus, quantityMinus.GetComponentInChildren<TMP_Text>(true), UiIconKey.Decrease, "−");
            UiIconSlot.Button(quantityPlus, quantityPlus.GetComponentInChildren<TMP_Text>(true), UiIconKey.Increase, "+");
            UiIconSlot.Button(quantityClear, quantityClear.GetComponentInChildren<TMP_Text>(true), UiIconKey.ClearQuantity, "0");
            UiIconSlot.Button(quantityMax, quantityMax.GetComponentInChildren<TMP_Text>(true), UiIconKey.Maximum, "MAX");
#endif
        }
        private void BindQuantityControls()
        {
            if (quantityInput == null) return;
            quantityInput.onValueChanged.AddListener(_ => { if (quantitySelection) RefreshQuantitySelection(); });
            // Generated fallback controls already bind their click handlers below.
            if (!HasLayouts) return;
            UiIconSlot.Button(quantityMinus, quantityMinus.GetComponentInChildren<TMP_Text>(true), UiIconKey.Decrease, "?");
            UiIconSlot.Button(quantityPlus, quantityPlus.GetComponentInChildren<TMP_Text>(true), UiIconKey.Increase, "+");
            UiIconSlot.Button(quantityClear, quantityClear.GetComponentInChildren<TMP_Text>(true), UiIconKey.ClearQuantity, "0");
            UiIconSlot.Button(quantityMax, quantityMax.GetComponentInChildren<TMP_Text>(true), UiIconKey.Maximum, "MAX");
            quantityMinus.onClick.AddListener(() => ChangeQuantity((long)quantityValue - 1));
            quantityPlus.onClick.AddListener(() => ChangeQuantity((long)quantityValue + 1));
            quantityClear.onClick.AddListener(() => ChangeQuantity(0));
            quantityMax.onClick.AddListener(() => ChangeQuantity(quantityCurrentStock()));
        }

#if UNITY_EDITOR
        private Button QuantityButton(string name, string label, float x, float y, float w, float h, Action clicked)
        {
            var rect = QuantityRect(quantityRoot.transform, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>(); ApplyQuantityButtonImage(image);
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            button.colors = confirmButton.colors; button.transition = confirmButton.transition;
            QuantityLabel(rect, "Label", label, 0, 0, w - 14, h - 10, 30, confirmLabel.color);
            button.onClick.AddListener(() => clicked()); return button;
        }
        private void ApplyQuantityButtonImage(Image image)
        {
            var source = confirmButton.GetComponent<Image>();
            image.sprite = source.sprite; image.type = source.type; image.preserveAspect = false;
            image.color = source.color;
            image.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier; image.raycastTarget = true;
        }
        private RectTransform QuantityRect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = gameObject.layer; go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(w, h); return rect;
        }
        private TMP_Text QuantityLabel(Transform parent, string name, string value, float x, float y, float w, float h, float size, Color color)
        {
            var rect = QuantityRect(parent, name, x, y, w, h); var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = confirmLabel.font; text.fontSharedMaterial = confirmLabel.fontSharedMaterial;
            text.text = value; text.color = color; text.fontSize = size; text.enableAutoSizing = true;
            text.fontSizeMin = size - 6; text.fontSizeMax = size; text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false; text.richText = false; return text;
        }
#endif
    }
}
