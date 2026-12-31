using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Uses the scene-authored label, preserving its layout and font overrides.
    internal static class LobbyPanelMessage
    {
        private static readonly System.Collections.Generic.Dictionary<int, string> greetings = new System.Collections.Generic.Dictionary<int, string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearGreetings() => greetings.Clear();
        private static TMP_Text Label(GameObject screen) => screen == null ? null : screen.transform.Find("Message/MessageText")?.GetComponent<TMP_Text>();
        public static void Reset(GameObject screen)
        {
            var label = Label(screen);
            if (label == null) return;
            int id = label.GetInstanceID();
            if (!greetings.TryGetValue(id, out var greeting)) greetings[id] = greeting = label.text;
            label.text = greeting;
        }
        public static void Set(GameObject screen, string text)
        {
            var label = Label(screen);
            if (label != null) label.text = text ?? "";
        }
        public static bool ShowResult(Component context, OperationDialogResult result)
        {
            if (context == null || string.IsNullOrEmpty(result?.messageText)) return false;
            var screen = MenuUiRegistry.For(context)?.root?.gameObject;
            if (Label(screen) == null) return false;
            Set(screen, result.messageText);
            return !result.keepResultDialog;
        }
    }

    public sealed class OperationDialogRequest
    {
        public string title, details, consumption, risk;
        public string confirmLabel = "진행";
        public CurrencyFlow.Origin currencyOrigin;
        public Sprite[] processingFrames;
        public float processingFramesPerSecond = 12;
        public string processingTitle;
        public Func<bool> canConfirm;
        public Action<Action<OperationDialogResult>> execute;
    }

    public sealed class OperationDialogResult
    {
        public bool success, keepResultDialog;
        public string title, details, messageText;
        public OperationDialogItem item;
        public static OperationDialogResult Unavailable(string message) =>
            new OperationDialogResult { title = "처리 확인", details = message };
    }

    public sealed class OperationDialogItem
    {
        public Sprite icon, frame;
        public string grade;
    }

    public enum OperationDialogState { Closed, Confirmation, Processing, Result }

    // Prefer the authored Lobby scene instance so scene overrides are used in play.
    // Resources prefabs remain a fallback for scenes without an authored instance.
    public sealed partial class OperationDialog : MonoBehaviour
    {
        public TMP_Text titleLabel, stateLabel, detailsLabel, consumptionLabel, riskLabel, noticeLabel;
        public TMP_Text confirmLabel, cancelLabel;
        public Button confirmButton, cancelButton;
        public ScrollRect scroll;
        public OperationDialogState State { get; private set; }
        public bool IsBusy => State != OperationDialogState.Closed;
        private static OperationDialog instance;
        private UnityEngine.Object owner;
        private OperationDialogRequest request;
        private int version;
        private GameObject previousSelection;
        [SerializeField] private Image processingImage;
        private Sprite[] processingFrames;
        private float processingElapsed, processingRate;
        private bool processingHidScroll, previousScrollActive;
        private Image resultItemFrame, resultItemIcon;
        private bool showingItem, itemPreviousStateActive, itemPreviousScrollActive;
        private bool buttonsBound;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeSceneDialogs()
        {
            instance = null;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var dialog in root.GetComponentsInChildren<OperationDialog>(true))
                {
                    // A saved visible authoring preview must never block ordinary play.
                    dialog.EnsureButtonsBound();
                    if (dialog.State == OperationDialogState.Closed) dialog.gameObject.SetActive(false);
                }
        }

        public static OperationDialog GetOrCreate(Component context)
        {
            Canvas canvas = context != null ? context.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (canvas == null) return null;
            var menuDialog = MenuUiRegistry.For(context)?.dialog;
            if (menuDialog != null) { menuDialog.EnsureButtonsBound(); return menuDialog; }
            if (instance != null && instance.GetComponentInParent<Canvas>()?.rootCanvas == canvas) return instance;
            foreach (var authored in canvas.GetComponentsInChildren<OperationDialog>(true))
            {
                instance = authored;
                instance.EnsureButtonsBound();
                return instance;
            }
            var prefab = Resources.Load<OperationDialog>("UI/OperationDialogEditable");
            if (prefab == null) prefab = Resources.Load<OperationDialog>("UI/OperationDialog");
            if (prefab == null) return null;
            instance = Instantiate(prefab, canvas.transform, false);
            instance.name = "SharedOperationDialog";
            instance.EnsureButtonsBound();
            return instance;
        }

        private void Awake() => EnsureButtonsBound();

        private void EnsureButtonsBound()
        {
            if (buttonsBound) return;
            buttonsBound = true;
            if (HasLayouts)
            {
                foreach (var view in layouts) BindButtons(view.confirm, view.cancel);
                BindQuantityControls();
            }
            else BindButtons(confirmButton, cancelButton);
        }

        public bool TryShowConfirmation(UnityEngine.Object operationOwner, OperationDialogRequest value)
        {
            if (value != null && value.currencyOrigin == null) value.currencyOrigin = CurrencyFlow.Current ?? CurrencyFlow.CaptureSelected();
            if (IsBusy || operationOwner == null || value == null || value.execute == null || value.canConfirm == null) return false;
            HideQuantitySelection();
            HideResultItem();
            UseLayout(0);
            owner = operationOwner;
            request = value;
            version++;
            State = OperationDialogState.Confirmation;
            if (EventSystem.current != null) previousSelection = EventSystem.current.currentSelectedGameObject;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            titleLabel.text = value.title ?? "최종 확인";
            stateLabel.text = "최종 확인";
            SetSections(value.details, value.consumption, value.risk);
            confirmLabel.text = value.confirmLabel ?? "진행";
            cancelLabel.text = "취소";
            confirmButton.gameObject.SetActive(true);
            cancelButton.gameObject.SetActive(true);
            RefreshValidation();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cancelButton.gameObject);
            return true;
        }

        private void SetSections(string details, string consumption, string risk)
        {
            detailsLabel.text = details ?? "";
            consumptionLabel.text = string.IsNullOrEmpty(consumption) ? "" : "소모 / 획득\n" + consumption;
            consumptionLabel.gameObject.SetActive(!string.IsNullOrEmpty(consumption));
            riskLabel.text = string.IsNullOrEmpty(risk) ? "" : "진행 전 확인\n" + risk;
            riskLabel.gameObject.SetActive(!string.IsNullOrEmpty(risk));
            Canvas.ForceUpdateCanvases();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        private bool IsValid()
        {
            if (owner == null || request == null) return false;
            try { return request.canConfirm(); }
            catch (Exception exception) { Debug.LogException(exception, this); return false; }
        }

        private void RefreshValidation()
        {
            if (quantitySelection) { RefreshQuantitySelection(); return; }
            bool valid = IsValid();
            confirmButton.interactable = valid;
            noticeLabel.text = valid ? "진행할 내용을 확인한 뒤 버튼을 눌러 주세요.\n내용이 길면 위아래로 스크롤해 주세요." :
                "선택 또는 보유 정보가 변경되었습니다.\n창을 닫고 다시 확인해 주세요.";
        }

        private void Update()
        {
            if (State == OperationDialogState.Confirmation) RefreshValidation();
            if (State == OperationDialogState.Processing && processingImage != null && processingImage.gameObject.activeSelf && processingFrames?.Length > 0)
            {
                processingElapsed += Time.unscaledDeltaTime;
                processingImage.sprite = processingFrames[Mathf.FloorToInt(processingElapsed * processingRate) % processingFrames.Length];
            }
        }

        private void ConfirmOrClose()
        {
            if (State == OperationDialogState.Result) { Close(); return; }
            if (State != OperationDialogState.Confirmation) return;
            if (quantitySelection) RefreshQuantitySelection();
            if (!IsValid()) { RefreshValidation(); return; }
            if (quantitySelection) { ConfirmQuantitySelection(); return; }
            var action = request.execute;
            int token = version;
            State = OperationDialogState.Processing;
            // Local Forge operations complete synchronously; keep the authored
            // confirmation until the result arrives without flashing a loading view.
            bool localForge = owner is ForgeScreenController;
            if (!localForge)
            {
            UseLayout(2);
            titleLabel.text = request.processingTitle ?? request.title ?? "?? ?";
            stateLabel.text = "처리 중";
            noticeLabel.text = "결과를 확인하고 있습니다. 잠시 기다려 주세요.";
            confirmButton.interactable = false;
            confirmButton.gameObject.SetActive(false);
            cancelButton.gameObject.SetActive(false);
            StartProcessingVisual();
            }
            try
            {
                using (CurrencyFlow.Use(request.currencyOrigin))
                action(result =>
                {
                    if (this == null || token != version || State != OperationDialogState.Processing) return;
                    PresentResult(result ?? OperationDialogResult.Unavailable("결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."));
                });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                if (token == version && State == OperationDialogState.Processing)
                    PresentResult(OperationDialogResult.Unavailable("결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."));
            }
        }

        private void PresentResult(OperationDialogResult result)
        {
            if (owner is Component component && LobbyPanelMessage.ShowResult(component, result))
            {
                Close();
                return;
            }
            HideQuantitySelection();
            StopProcessingVisual();
            HideResultItem();
            UseLayout(result.item == null ? 3 : result.success ? 4 : 5);
            if (HasLayouts)
            {
                resultItemFrame = result.success ? authoredSuccessFrame : authoredFailureFrame;
                resultItemIcon = result.success ? authoredSuccessIcon : authoredFailureIcon;
            }
            State = OperationDialogState.Result;
            request = null;
            owner = null;
            gameObject.SetActive(true);
            titleLabel.text = result.title ?? "처리 결과";
            stateLabel.text = result.success ? "완료" : "결과 확인";
            SetSections(result.details, null, null);
            if (result.item != null) ShowResultItem(result.item);
            noticeLabel.text = "";
            cancelButton.gameObject.SetActive(false);
            confirmButton.gameObject.SetActive(true);
            confirmButton.interactable = true;
            confirmLabel.text = "닫기";
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(confirmButton.gameObject);
        }

        public static void ShowResult(Component context, OperationDialogResult result, bool showInMessage = true)
        {
            if (showInMessage && LobbyPanelMessage.ShowResult(context, result)) return;
            var dialog = GetOrCreate(context);
            if (dialog == null || dialog.IsBusy) return;
            dialog.version++;
            dialog.PresentResult(result ?? OperationDialogResult.Unavailable("결과를 확인할 수 없습니다."));
        }

        public bool Cancel()
        {
            if (State != OperationDialogState.Confirmation && State != OperationDialogState.Result) return false;
            Close();
            return true;
        }

        private void Close()
        {
            HideQuantitySelection();
            StopProcessingVisual();
            HideResultItem();
            version++;
            request = null;
            owner = null;
            State = OperationDialogState.Closed;
            gameObject.SetActive(false);
            if (EventSystem.current != null && previousSelection != null && previousSelection.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousSelection);
        }

        private void OnDestroy()
        {
            version++;
            if (instance == this) instance = null;
        }

        private void StartProcessingVisual()
        {
            processingFrames = request.processingFrames;
            if (processingFrames == null || processingFrames.Length == 0) return;
            if (processingImage == null)
            {
#if UNITY_EDITOR
                if (Application.isPlaying) return;
                var go = new GameObject("ProcessingAnimation", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(titleLabel.transform.parent, false); go.layer = gameObject.layer;
                processingImage = go.GetComponent<Image>(); processingImage.raycastTarget = false; processingImage.preserveAspect = true;
                var rect = processingImage.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
                rect.anchoredPosition = new Vector2(0, -20); rect.sizeDelta = new Vector2(420, 420);
#else
                return;
#endif
            }
            if (scroll != null) { previousScrollActive = scroll.gameObject.activeSelf; scroll.gameObject.SetActive(false); processingHidScroll = true; }
            processingElapsed = 0; processingRate = Mathf.Clamp(request.processingFramesPerSecond, 1, 60);
            processingImage.sprite = processingFrames[0]; processingImage.gameObject.SetActive(true);
            titleLabel.text = request.processingTitle ?? "처리 중";
        }
        private void StopProcessingVisual()
        {
            if (processingImage != null) processingImage.gameObject.SetActive(false);
            if (processingHidScroll && scroll != null) scroll.gameObject.SetActive(previousScrollActive);
            processingHidScroll = false; processingFrames = null;
        }

        private void ShowResultItem(OperationDialogItem item)
        {
            if (resultItemFrame == null)
            {
#if UNITY_EDITOR
                if (Application.isPlaying) return;
                var go = new GameObject("ResultItemSlot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(titleLabel.transform.parent, false); go.layer = gameObject.layer;
                resultItemFrame = go.GetComponent<Image>(); resultItemFrame.preserveAspect = true; resultItemFrame.raycastTarget = false;
                var rect = resultItemFrame.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
                rect.anchoredPosition = new Vector2(0, -20); rect.sizeDelta = new Vector2(420, 420);
                var icon = new GameObject("ItemIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                icon.transform.SetParent(go.transform, false); icon.layer = go.layer;
                resultItemIcon = icon.GetComponent<Image>(); resultItemIcon.raycastTarget = false; resultItemIcon.preserveAspect = true;
                var ir = resultItemIcon.rectTransform; ir.anchorMin = ir.anchorMax = ir.pivot = Vector2.one * .5f;
                ir.anchoredPosition = Vector2.zero; ir.sizeDelta = new Vector2(310, 310);
#else
                return;
#endif
            }
            itemPreviousStateActive = stateLabel.gameObject.activeSelf;
            itemPreviousScrollActive = scroll != null && scroll.gameObject.activeSelf;
            showingItem = true; stateLabel.gameObject.SetActive(false); if (scroll != null) scroll.gameObject.SetActive(false);
            GradeSlotAppearance.BindFrame(resultItemFrame, item.frame); resultItemIcon.sprite = item.icon; resultItemIcon.enabled = item.icon != null;
            resultItemFrame.gameObject.SetActive(true); GradeEffectController.Apply(resultItemFrame, item.grade, true);
        }
        private void HideResultItem()
        {
            if (resultItemFrame != null) resultItemFrame.gameObject.SetActive(false);
            if (!showingItem) return;
            stateLabel.gameObject.SetActive(itemPreviousStateActive);
            if (scroll != null) scroll.gameObject.SetActive(itemPreviousScrollActive);
            showingItem = false;
        }
    }
}
