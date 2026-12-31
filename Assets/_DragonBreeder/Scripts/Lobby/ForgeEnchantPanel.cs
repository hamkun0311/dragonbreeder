using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ForgeEnchantPanel : MonoBehaviour
    {
        public ForgeScreenController forge;
        public ForgeEnchantOperations operations;
        public Button mainButton, materialButton, manualButton, automaticButton, guaranteedButton;
        public Image mainFrame, materialFrame, mainIcon, materialIcon;
        public TMP_Text mainLevel, materialLevel, mainName, materialName;
        public TMP_Text previewStatus, chanceValue, goldValue, rubyValue;
        public TMP_Text[] optionLabels;
        public Button nextOptionsButton;
        public GameObject confirmation;
        public TMP_Text confirmationTitle, confirmationBody;
        public Button confirmButton, cancelButton;

        private EquipmentSelectionPopup popup;
        private DragonBreederPlayerDataService service;
        private string mainId, materialId;
        private DragonBreederEquipment main, material;
        private ForgeEnchantPreview preview;
        private readonly List<string> optionLines = new List<string>();
        private readonly List<bool> addedOptionLines = new List<bool>();
        private int optionPage, previewVersion;
        private bool loadingPreview, executing;
        private string notice;
        private ForgeEnchantMode requestedMode;
        private DragonBreederEquipment executingItem;
        private string executingItemId;

        private void Awake()
        {
            if (previewStatus != null) previewStatus.enabled = false;
            mainButton.onClick.AddListener(() => OpenSelection(false));
            materialButton.onClick.AddListener(() => OpenSelection(true));
            manualButton.onClick.AddListener(() => RequestEnchant(ForgeEnchantMode.Manual));
            if (automaticButton != null) { automaticButton.onClick.RemoveAllListeners(); automaticButton.gameObject.SetActive(false); }
            guaranteedButton.onClick.AddListener(() => RequestEnchant(ForgeEnchantMode.Guaranteed));
            nextOptionsButton.onClick.AddListener(() => { optionPage++; RenderOptions(); });
            if (confirmButton != null) confirmButton.onClick.AddListener(Execute);
            if (cancelButton != null) cancelButton.onClick.AddListener(() => { if (confirmation != null) confirmation.SetActive(false); });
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
            loadingPreview = false;
            if (popup != null) popup.gameObject.SetActive(false);
            if (confirmation != null) confirmation.SetActive(false);
        }

        private DragonBreederPlayerData Data => DragonBreederPlayerDataService.Instance?.Data;

        public static bool IsProtected(DragonBreederPlayerData data, DragonBreederEquipment item)
        {
            if (data == null || item == null || item.locked) return true;
            foreach (DragonBreederLoadoutEntry loadout in data.Loadout?.entries ?? Array.Empty<DragonBreederLoadoutEntry>())
                if (loadout?.equipmentIds != null && Array.IndexOf(loadout.equipmentIds, item.instanceId) >= 0) return true;
            string[] draftIds = data.ActiveLoadout()?.equipmentIds;
            return draftIds != null && Array.IndexOf(draftIds, item.instanceId) >= 0;
        }

        private bool CanSelect(DragonBreederEquipment item, bool asMaterial)
        {
            if (IsProtected(Data, item) || string.IsNullOrEmpty(item.instanceId) || forge.IsEquipmentBusy(item.instanceId, this)) return false;
            if (!asMaterial) return item.instanceId != materialId;
            return main != null && item.instanceId != main.instanceId &&
                string.Equals(item.grade, main.grade, StringComparison.OrdinalIgnoreCase);
        }

        private void OpenSelection(bool asMaterial)
        {
            if (executing || forge.equipmentPopupSource == null || (asMaterial && main == null)) return;
            if (popup == null)
            {
                popup = MenuUiRegistry.For(this)?.enchantEquipment;
                if (popup == null) popup = Instantiate(forge.equipmentPopupSource, forge.transform);
                popup.name = "EnchantEquipmentPopup";
                Button close = popup.transform.Find("Close")?.GetComponent<Button>();
                if (close != null) close.onClick.AddListener(() => popup.gameObject.SetActive(false));
            }
            popup.OpenForForge(item => Select(item, asMaterial), item => CanSelect(item, asMaterial),
                asMaterial ? "장비 선택" : "장비 선택",
                asMaterial ? "동일 등급의 다른 장비를 선택하세요. 잠금·장착 장비는 사용할 수 없습니다."
                      : "잠금·장착 중인 장비는 사용할 수 없습니다.", asMaterial,
                () => ClearSelection(asMaterial), asMaterial ? materialId : mainId);
        }

        private void ClearSelection(bool asMaterial)
        {
            if (executing) return;
            if (asMaterial) materialId = null;
            else mainId = materialId = null;
            notice = "";
            OnDataChanged();
        }

        public bool HasRegisteredEquipment(string instanceId) =>
            !string.IsNullOrEmpty(instanceId) && (mainId == instanceId || materialId == instanceId);

        public void ClearRegisteredSelections()
        {
            mainId = materialId = null;
            main = material = null;
            if (isActiveAndEnabled) OnDataChanged();
        }

        private void Select(DragonBreederEquipment item, bool asMaterial)
        {
            if (executing) return;
            // Revalidate when the callback arrives, rather than trusting a stale cell.
            DragonBreederEquipment current = Data?.FindEquipment(item?.instanceId);
            if (!CanSelect(current, asMaterial)) return;
            if (asMaterial) materialId = current.instanceId;
            else mainId = current.instanceId;
            notice = "";
            OnDataChanged();
        }

        private void ResolveSelection()
        {
            main = Data?.FindEquipment(mainId);
            if (!CanSelect(main, false)) { main = null; mainId = null; }
            material = Data?.FindEquipment(materialId);
            if (main == null || !CanSelect(material, true)) { material = null; materialId = null; }
        }

        private void OnDataChanged()
        {
            if (!isActiveAndEnabled) return;
            // A changed inventory/quote must be confirmed again with current costs.
            if (confirmation != null) confirmation.SetActive(false);
            ResolveSelection();
            preview = null;
            loadingPreview = false;
            optionPage = 0;
            int version = ++previewVersion;
            Refresh();
            if (main == null || material == null || operations == null || executing) return;
            loadingPreview = true;
            Refresh();
            try
            {
                operations.Preview(main.instanceId, material.instanceId, result =>
                {
                    if (this == null || !isActiveAndEnabled || version != previewVersion) return;
                    loadingPreview = false;
                    preview = result;
                    notice = result?.notice ?? "";
                    Refresh();
                });
            }
            catch (Exception exception)
            {
                loadingPreview = false;
                Debug.LogException(exception, this);
                notice = "인챈트 정보를 확인할 수 없습니다.";
                Refresh();
            }
        }

        private Sprite Frame(DragonBreederEquipment item)
        {
            return forge.emptySlotFrame;
        }

        private void RenderSlot(DragonBreederEquipment item, Image frame, Image icon, TMP_Text level, TMP_Text label, string role)
        {
            GradeSlotAppearance.BindFrame(frame, Frame(item));
            GradeEffectController.Apply(frame, item?.grade, item != null);
            icon.sprite = item != null && forge.icons != null ? forge.icons.EquipmentFor(item.itemType, item.grade) : null;
            icon.enabled = icon.sprite != null;
            level.text = item == null ? "" : "+" + item.enhancementLevel;
            string itemName = item == null ? "선택" : forge.equipmentPopupSource.DisplayName(item);
            label.text = role + " · " + itemName;
        }

        private void Refresh()
        {
            RenderSlot(main, mainFrame, mainIcon, mainLevel, mainName, "주 장비");
            RenderSlot(material, materialFrame, materialIcon, materialLevel, materialName, "재료 장비");
            mainButton.interactable = !executing;
            materialButton.interactable = main != null && !executing;
            chanceValue.text = "성공 확률\n" + (ValidChance ? preview.chancePercent.ToString("0.##") + "%" : "—");
            goldValue.text = (ValidGold ? preview.goldCost.ToString("N0") : "—") + "\n인챈트";
            rubyValue.text = preview != null && preview.hasRubyCost && preview.rubyCost >= 0 ? preview.rubyCost.ToString("N0") : "—";
            manualButton.interactable = CanExecute(ForgeEnchantMode.Manual);
            if (automaticButton != null) automaticButton.interactable = false;
            guaranteedButton.interactable = CanExecute(ForgeEnchantMode.Guaranteed);
            if (!executing && operations == null) notice = "인챈트 준비 중";
            else if (executing) notice = "인챈트 진행 중…";
            else if (preview != null && !string.IsNullOrEmpty(preview.notice)) notice = preview.notice;
            BuildOptionLines();
            if (!string.IsNullOrEmpty(notice)) previewStatus.text = notice + " · " + previewStatus.text;
            RenderOptions();
        }

        private bool ValidChance => preview != null && preview.hasChance && !double.IsNaN(preview.chancePercent) &&
            !double.IsInfinity(preview.chancePercent) && preview.chancePercent >= 0 && preview.chancePercent <= 100;
        private bool ValidGold => preview != null && preview.hasGoldCost && preview.goldCost >= 0;

        private bool CanExecute(ForgeEnchantMode mode)
        {
            if (mode != ForgeEnchantMode.Manual && mode != ForgeEnchantMode.Guaranteed) return false;
            if (operations == null || executing || loadingPreview || main == null || material == null || preview == null ||
                (preview.exactOptions && preview.options != null && preview.options.Length > 8) ||
                IsProtected(Data, Data?.FindEquipment(mainId)) || IsProtected(Data, Data?.FindEquipment(materialId)) ||
                main.instanceId == material.instanceId ||
                !string.Equals(main.grade, material.grade, StringComparison.OrdinalIgnoreCase)) return false;
            DragonBreederPlayerDataService currentService = DragonBreederPlayerDataService.Instance;
            if (currentService == null || !currentService.IsReady || currentService.IsLoadoutCommitPending || Data.HasLoadoutDraft) return false;
            if (mode == ForgeEnchantMode.Guaranteed)
                return preview.canGuaranteed && preview.hasRubyCost && preview.rubyCost >= 0 && Data.Ruby >= preview.rubyCost;
            return ValidChance && ValidGold && Data.Gold >= preview.goldCost &&
                preview.canManual;
        }

        private string OptionName(string id, out string unit)
        {
            foreach (EquipmentSelectionPopup.OptionName entry in forge.equipmentPopupSource.optionNames ?? Array.Empty<EquipmentSelectionPopup.OptionName>())
                if (entry.id == id) { unit = entry.unit; return entry.name; }
            unit = "";
            return id;
        }

        private void BuildOptionLines()
        {
            optionLines.Clear();
            addedOptionLines.Clear();
            if (main == null)
            {
                previewStatus.text = "주 장비와 재료 장비를 선택하세요";
                return;
            }
            if (material == null)
            {
                foreach (var option in main.options ?? Array.Empty<DragonBreederEquipmentOption>())
                    if (option != null)
                        AddOptionLine(OptionName(option.id, out string unit) + "  " + option.value + unit);
                previewStatus.text = "보유 옵션 · 재료 장비를 선택하세요";
                return;
            }
            if (preview?.options != null)
            {
                // A provider must not present more than eight options as a final result.
                if (preview.exactOptions && preview.options.Length > 8)
                {
                    previewStatus.text = "결과 옵션을 확인할 수 없습니다.";
                    return;
                }
                // A candidate-only preview must not hide the currently owned options.
                if (!preview.exactOptions)
                    foreach (var current in main.options ?? Array.Empty<DragonBreederEquipmentOption>())
                        if (current != null && !Array.Exists(preview.options, candidate => candidate != null && candidate.optionId == current.id))
                            AddOptionLine(OptionName(current.id, out string unit) + "  " + current.value + unit);
                foreach (ForgeEnchantOptionPreview option in preview.options)
                {
                    if (option == null) continue;
                    string name = OptionName(option.optionId, out _);
                    string line = name + "  " + option.valueText + (option.possible ? " (가능)" : "");
                    bool existing = Array.Exists(main.options ?? Array.Empty<DragonBreederEquipmentOption>(),
                        current => current != null && current.id == option.optionId);
                    AddOptionLine(existing ? line : ForgeOptionText.Added(line), !existing);
                }
                previewStatus.text = preview.exactOptions ? "성공 시 결과 예상" : "가능 옵션 후보 · 결과 미확정";
                return;
            }

            // Display input facts only. Summation, caps, new options and random
            // selection are intentionally left to the absent enchant provider.
            var ids = new List<string>();
            foreach (DragonBreederEquipmentOption option in (main.options ?? Array.Empty<DragonBreederEquipmentOption>())
                .Concat(material.options ?? Array.Empty<DragonBreederEquipmentOption>()))
                if (option != null && !string.IsNullOrEmpty(option.id) && !ids.Contains(option.id)) ids.Add(option.id);
            foreach (string id in ids)
            {
                string name = OptionName(id, out string unit);
                var mainValues = (main.options ?? Array.Empty<DragonBreederEquipmentOption>())
                    .Where(x => x != null && x.id == id).Select(x => x.value + unit);
                var materialValues = (material.options ?? Array.Empty<DragonBreederEquipmentOption>())
                    .Where(x => x != null && x.id == id).Select(x => x.value + unit);
                string left = string.Join(", ", mainValues);
                string right = string.Join(", ", materialValues);
                if (left.Length == 0)
                    AddOptionLine(ForgeOptionText.Added(name + "  " + right), true);
                else
                    AddOptionLine(name + "  " + left + (right.Length == 0 ? "" : "  " + ForgeOptionText.Added("(재료 +" + right + ")")));
            }
            previewStatus.text = loadingPreview ? "예상 결과 확인 중…" : "보유 옵션 / 초록색: 재료 후보 · 결과 미확정";
        }

        private void AddOptionLine(string text, bool added = false)
        {
            optionLines.Add(text);
            addedOptionLines.Add(added);
        }

        private void RenderOptions()
        {
            int pages = Math.Max(1, (optionLines.Count + 7) / 8);
            optionPage %= pages;
            for (int i = 0; i < optionLabels.Length; i++)
            {
                int index = optionPage * 8 + i;
                optionLabels[i].text = index < optionLines.Count ? optionLines[index] : "—";
                AuthoredGraphicStates.Apply(optionLabels[i], index < addedOptionLines.Count && addedOptionLines[index] ? "Added" : null);
            }
            nextOptionsButton.gameObject.SetActive(pages > 1);
            TMP_Text pageText = nextOptionsButton.GetComponentInChildren<TMP_Text>();
            if (pageText != null) pageText.text = "후보 " + (optionPage + 1) + "/" + pages + " · 영역 터치";
        }

        private void RequestEnchant(ForgeEnchantMode mode)
        {
            if (!CanExecute(mode)) return;
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog != null && dialog.IsBusy) return;
            requestedMode = mode;
            Execute();
        }

        private void Execute() => Execute(result => OperationDialog.ShowResult(this, result));

        private void Execute(Action<OperationDialogResult> finished)
        {
            if (!CanExecute(requestedMode) || !forge.TryBeginEquipmentOperation(this, mainId, materialId))
            {
                finished?.Invoke(OperationDialogResult.Unavailable("인챈트 대상 또는 보유 정보가 변경되었습니다."));
                return;
            }
            executingItemId = mainId;
            executingItem = JsonUtility.FromJson<DragonBreederEquipment>(JsonUtility.ToJson(main));
            executing = true;
            Refresh();
            try { using (CurrencyFlow.Use(requestedMode == ForgeEnchantMode.Guaranteed ? guaranteedButton : manualButton))
                operations.Execute(requestedMode, mainId, materialId, result => Complete(result, finished)); }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                Complete(new ForgeEnchantExecutionResult { message = "인챈트 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요." }, finished);
            }
        }

        private void Complete(ForgeEnchantExecutionResult result, Action<OperationDialogResult> finished)
        {
            if (this == null || !executing) return;
            var resultItem = result?.targetDestroyed == true ? executingItem : Data?.FindEquipment(executingItemId) ?? executingItem;
            string completedItemId = executingItemId;
            executingItem = null; executingItemId = null;
            executing = false;
            forge.EndEquipmentOperation(this);
            notice = "";
            if (result != null && result.ok && result.targetDestroyed) { mainId = null; materialId = null; }
            OnDataChanged();
            bool hasOutcome = result != null && result.ok && result.attempts > 0;
            bool success = hasOutcome && result.successes > 0 && !result.targetDestroyed;
            if (hasOutcome)
            {
                forge.ShowOperationResult(success);
                ForgeResultFeedback.PlayFor(forge, success);
            }
            string details = hasOutcome ? "" : result?.message ?? "인챈트 결과를 확인할 수 없습니다.";
            finished?.Invoke(new OperationDialogResult { messageText = hasOutcome ? ForgeScreenController.EquipmentDialogue("인챈트", success) : null, title = hasOutcome ? success ? "성공" : "실패" : "인챈트 결과 확인", details = details,
                success = success, item = hasOutcome ? forge.ResultItem(resultItem) : null });
        }
    }
}
