using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed partial class OperationDialog
    {
        [Serializable]
        public sealed class Layout
        {
            public GameObject panel;
            public TMP_Text title, state, details, consumption, risk, notice, confirmText, cancelText;
            public Button confirm, cancel;
            public ScrollRect scroll;
        }

        // Confirmation, quantity, processing, message result, success, failure.
        [SerializeField] private Layout[] layouts;
        private bool HasLayouts => layouts != null && layouts.Length == 6;

        private void UseLayout(int index)
        {
            if (!HasLayouts) return;
            for (int i = 0; i < layouts.Length; i++) layouts[i].panel.SetActive(i == index);
            var view = layouts[index];
            titleLabel = view.title; stateLabel = view.state; detailsLabel = view.details;
            consumptionLabel = view.consumption; riskLabel = view.risk; noticeLabel = view.notice;
            confirmLabel = view.confirmText; cancelLabel = view.cancelText;
            confirmButton = view.confirm; cancelButton = view.cancel; scroll = view.scroll;
        }

        private void BindButtons(Button confirm, Button cancel)
        {
            confirm.onClick.AddListener(ConfirmOrClose);
            cancel.onClick.AddListener(() => Cancel());
        }

#if UNITY_EDITOR
        public Layout CaptureAuthoringLayout()
        {
            return new Layout { panel = titleLabel.transform.parent.gameObject,
                title = titleLabel, state = stateLabel, details = detailsLabel,
                consumption = consumptionLabel, risk = riskLabel, notice = noticeLabel,
                confirmText = confirmLabel, cancelText = cancelLabel,
                confirm = confirmButton, cancel = cancelButton, scroll = scroll };
        }

        public void CreateAuthoringContent(int mode)
        {
            if (mode == 1) EnsureQuantityControls();
            if (mode == 2)
            {
                request = new OperationDialogRequest { processingFrames = new Sprite[1] };
                StartProcessingVisual(); request = null;
            }
            if (mode >= 4) ShowResultItem(new OperationDialogItem());
        }

        public void SetAuthoringLayouts(Layout[] value, OperationDialog quantity,
            OperationDialog processing, OperationDialog success, OperationDialog failure)
        {
            layouts = value;
            quantityRoot = quantity.quantityRoot; quantityInput = quantity.quantityInput;
            quantityStockLabel = quantity.quantityStockLabel;
            quantityMinus = quantity.quantityMinus; quantityPlus = quantity.quantityPlus;
            quantityMax = quantity.quantityMax; quantityClear = quantity.quantityClear;
            processingImage = processing.processingImage;
            authoredSuccessFrame = success.resultItemFrame; authoredSuccessIcon = success.resultItemIcon;
            authoredFailureFrame = failure.resultItemFrame; authoredFailureIcon = failure.resultItemIcon;
            showingItem = false; processingHidScroll = false;
            UseLayout(0);
        }
#endif
        [SerializeField] private Image authoredSuccessFrame, authoredSuccessIcon, authoredFailureFrame, authoredFailureIcon;
    }
}
