using System;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ForgeUpgradePanel : MonoBehaviour
    {
        public ForgeScreenController forge;
        public ForgeUpgradeOperations operations;
        public Button[] slots;
        public Image[] frames, icons;
        public TMP_Text[] levels, itemNames, emptyMarks;
        public TMP_Text currentGrade, resultGrade, chanceValue, goldValue, status;
        public Button manualButton, automaticButton;

        // Legacy serialized hooks are retained for existing scene references.
        public bool confirmationAvailable;
        public UnityEvent<bool> confirmationRequested = new UnityEvent<bool>();

        private static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        private static readonly Color[] GradeColors =
        {
            new Color(.30f, .34f, .38f), new Color(.08f, .40f, .18f), new Color(.08f, .29f, .64f),
            new Color(.46f, .14f, .61f), new Color(.50f, .32f, .02f)
        };
        private readonly string[] selectedIds = new string[3];
        private readonly DragonBreederEquipment[] selected = new DragonBreederEquipment[3];
        private EquipmentSelectionPopup popup;
        private DragonBreederPlayerDataService service;
        private ForgeUpgradePreview preview;
        private int previewVersion;
        private bool previewPending, executing;
        private string resultMessage;
        private DragonBreederPlayerData Data => DragonBreederPlayerDataService.Instance?.Data;
        private int MainRank => selected[0] == null ? -1 : Array.IndexOf(Grades, selected[0].grade?.ToUpperInvariant());

        private void Awake()
        {
            if (status != null) status.enabled = false;
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                slots[i].onClick.AddListener(() => OpenSelection(index));
            }
            manualButton.onClick.AddListener(() => RequestUpgrade(false));
            if (automaticButton != null) { automaticButton.onClick.RemoveAllListeners(); automaticButton.gameObject.SetActive(false); }
        }

        private void OnEnable()
        {
            service = DragonBreederPlayerDataService.Instance;
            if (service != null) service.DataChanged += OnDataChanged;
            OnDataChanged();
        }

        private void OnDisable()
        {
            if (service != null) service.DataChanged -= OnDataChanged;
            service = null;
            previewVersion++;
            previewPending = false;
            if (popup != null) popup.gameObject.SetActive(false);
        }

        private bool Eligible(DragonBreederEquipment item, int index)
        {
            if (ForgeEnchantPanel.IsProtected(Data, item) || string.IsNullOrEmpty(item.instanceId) || forge.IsEquipmentBusy(item.instanceId, this)) return false;
            int rank = Array.IndexOf(Grades, item.grade?.ToUpperInvariant());
            if (rank < 0) return false;
            for (int i = 0; i < selectedIds.Length; i++)
                if (i != index && selectedIds[i] == item.instanceId) return false;
            if (index == 0) return true;
            if (MainRank < 0 || MainRank == Grades.Length - 1 ||
                !string.Equals(item.grade, selected[0].grade, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        private void OpenSelection(int index)
        {
            if (executing || (index > 0 && (MainRank < 0 || MainRank == Grades.Length - 1))) return;
            if (popup == null)
            {
                popup = MenuUiRegistry.For(this)?.upgradeEquipment;
                if (popup == null) popup = Instantiate(forge.equipmentPopupSource, forge.transform);
                popup.name = "UpgradeEquipmentPopup";
                Button close = popup.transform.Find("Close")?.GetComponent<Button>();
                if (close != null) close.onClick.AddListener(() => popup.gameObject.SetActive(false));
            }
            popup.OpenForForge(item => Select(item, index), item => Eligible(item, index),
                index == 0 ? "장비 선택" : "장비 " + index + " 선택",
                index == 0 ? "잠금·장착 중인 장비는 사용할 수 없습니다."
                    : "동일 등급의 다른 장비를 선택하세요. 잠금·장착 장비는 사용할 수 없습니다.", index > 0,
                () => ClearSelection(index), selectedIds[index]);
        }

        private void ClearSelection(int index)
        {
            if (executing) return;
            selectedIds[index] = null;
            if (index == 0) selectedIds[1] = selectedIds[2] = null;
            resultMessage = null;
            OnDataChanged();
        }

        public bool HasRegisteredEquipment(string instanceId) =>
            !string.IsNullOrEmpty(instanceId) && Array.IndexOf(selectedIds, instanceId) >= 0;

        public void ClearRegisteredSelections()
        {
            Array.Clear(selectedIds, 0, selectedIds.Length);
            Array.Clear(selected, 0, selected.Length);
            if (isActiveAndEnabled) OnDataChanged();
        }

        private void Select(DragonBreederEquipment item, int index)
        {
            if (executing) return;
            DragonBreederEquipment current = Data?.FindEquipment(item?.instanceId);
            if (!Eligible(current, index)) return;
            selectedIds[index] = current.instanceId;
            resultMessage = null;
            OnDataChanged();
        }

        private void OnDataChanged()
        {
            if (!isActiveAndEnabled) return;
            for (int i = 0; i < selected.Length; i++)
            {
                selected[i] = Data?.FindEquipment(selectedIds[i]);
                if (!Eligible(selected[i], i)) { selected[i] = null; selectedIds[i] = null; }
            }
            preview = null;
            previewPending = false;
            int version = ++previewVersion;
            Refresh();
            if (!HasAllEquipment || operations == null || executing) return;
            previewPending = true;
            Refresh();
            try
            {
                operations.Preview(selectedIds[0], selectedIds[1], selectedIds[2], result =>
                {
                    if (this == null || !isActiveAndEnabled || version != previewVersion) return;
                    previewPending = false;
                    preview = result;
                    Refresh();
                });
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                previewPending = false;
                resultMessage = "업그레이드 정보를 확인할 수 없습니다.";
                Refresh();
            }
        }

        private bool HasAllEquipment => selected[0] != null && selected[1] != null && selected[2] != null && MainRank >= 0 && MainRank < 4;
        private bool ValidChance => preview != null && preview.hasChance && !double.IsNaN(preview.chancePercent) &&
            !double.IsInfinity(preview.chancePercent) && preview.chancePercent >= 0 && preview.chancePercent <= 100;
        private bool ValidCost => preview != null && preview.hasGoldCost && preview.goldCost >= 0;

        private void Refresh()
        {
            for (int i = 0; i < selected.Length; i++)
            {
                DragonBreederEquipment item = selected[i];
                int rank = item == null ? -1 : Array.IndexOf(Grades, item.grade?.ToUpperInvariant());
                GradeSlotAppearance.BindFrame(frames[i], forge.emptySlotFrame);
                GradeEffectController.Apply(frames[i], item?.grade, item != null);
                icons[i].sprite = item != null && forge.icons != null ? forge.icons.EquipmentFor(item.itemType, item.grade) : null;
                icons[i].enabled = icons[i].sprite != null;
                levels[i].text = item == null ? "" : "+" + item.enhancementLevel;
                emptyMarks[i].gameObject.SetActive(item == null);
                itemNames[i].text = item == null ? "선택" : forge.equipmentPopupSource.DisplayName(item);
                slots[i].interactable = !executing && (i == 0 || (MainRank >= 0 && MainRank < 4));
            }
            int mainRank = MainRank;
            currentGrade.text = mainRank < 0 ? "—" : Grades[mainRank];
            resultGrade.text = mainRank < 0 ? "—" : mainRank == 4 ? "최대 등급" : Grades[mainRank + 1];
            AuthoredGraphicStates.Apply(currentGrade, mainRank < 0 ? null : Grades[mainRank]);
            AuthoredGraphicStates.Apply(resultGrade, mainRank < 0 ? null : Grades[Math.Min(mainRank + 1, 4)]);
            chanceValue.text = "업그레이드 확률\n" + (ValidChance ? preview.chancePercent.ToString("0.##") + "%" : "—");
            goldValue.text = (ValidCost ? preview.goldCost.ToString("N0") : "—") + "\n업그레이드";
            manualButton.interactable = CanProceed(false);
            if (automaticButton != null) automaticButton.interactable = false;
            status.text = executing ? "업그레이드 진행 중…" : mainRank == 4 ? "S급은 최대 등급입니다." :
                !string.IsNullOrEmpty(resultMessage) ? resultMessage : operations == null
                    ? (HasAllEquipment ? "업그레이드 기능 준비 중입니다." : "업그레이드 준비 중 · 동일 등급 재료 장비 2개를 선택하세요") :
                previewPending ? "업그레이드 정보를 확인하고 있습니다." : preview?.notice ?? "주 장비와 재료 장비를 선택하세요";
        }

        private bool CanProceed(bool automatic)
        {
            if (automatic) return false;
            if (operations == null || executing || previewPending || !HasAllEquipment || !ValidChance || !ValidCost ||
                preview == null || !preview.canManual) return false;
            DragonBreederPlayerDataService current = DragonBreederPlayerDataService.Instance;
            if (current == null || !current.IsReady || current.IsLoadoutCommitPending || Data.HasLoadoutDraft || Data.Gold < preview.goldCost) return false;
            for (int i = 0; i < selected.Length; i++) if (!Eligible(Data.FindEquipment(selectedIds[i]), i)) return false;
            return true;
        }

        private void RequestUpgrade(bool automatic)
        {
            if (!CanProceed(automatic)) return;
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog != null && dialog.IsBusy) return;
            ExecuteConfirmed(automatic);
        }

        public void ExecuteConfirmed(bool automatic) => ExecuteConfirmed(automatic, result => OperationDialog.ShowResult(this, result));

        private void ExecuteConfirmed(bool automatic, Action<OperationDialogResult> finished)
        {
            if (!CanProceed(automatic) || !forge.TryBeginEquipmentOperation(this, selectedIds))
            {
                finished(OperationDialogResult.Unavailable("업그레이드 대상 또는 보유 정보가 변경되었습니다."));
                return;
            }
            string targetId = selectedIds[0];
            var originalItem = JsonUtility.FromJson<DragonBreederEquipment>(JsonUtility.ToJson(Data.FindEquipment(targetId)));
            executing = true;
            Refresh();
            try
            {
                using (CurrencyFlow.Use(manualButton))
                operations.Execute(false, selectedIds[0], selectedIds[1], selectedIds[2], result =>
                {
                    if (this == null || !executing) return;
                    var resultItem = result?.targetDestroyed == true ? originalItem : Data.FindEquipment(targetId) ?? originalItem;
                    executing = false;
                    forge.EndEquipmentOperation(this);
                    if (result != null && result.ok)
                    {
                        selectedIds[1] = selectedIds[2] = null;
                        if (result.targetDestroyed) selectedIds[0] = null;
                    }
                    bool success = result != null && result.ok && !result.targetDestroyed;
                    if (result != null && result.ok)
                    {
                        forge.ShowOperationResult(success);
                        ForgeResultFeedback.PlayFor(forge, success);
                    }
                    resultMessage = result != null && result.ok ? "" : result?.message ?? "결과를 확인할 수 없습니다.";
                    OnDataChanged();
                    finished(new OperationDialogResult { messageText = result != null && result.ok ? ForgeScreenController.EquipmentDialogue("업그레이드", success) : null, title = result != null && result.ok ? success ? "성공" : "실패" : "업그레이드 결과 확인",
                        success = success, details = resultMessage, item = result != null && result.ok ? forge.ResultItem(resultItem) : null });
                });
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                executing = false;
                forge.EndEquipmentOperation(this);
                resultMessage = "업그레이드를 처리할 수 없습니다.";
                Refresh();
                finished(OperationDialogResult.Unavailable("업그레이드 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."));
            }
        }
    }
}
