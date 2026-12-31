using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed partial class EquipmentSelectionPopup : MonoBehaviour
    {
        [Serializable] public struct ItemName { public string id; public string name; }
        [Serializable] public struct OptionName { public string id; public string name; public string unit; }

        public CharacterUiIconCatalog icons;
        public Sprite[] gradeFrames;
        public Sprite emptyFrame;
        public EquipmentInventoryCellView cellPrefab;
        public RectTransform content;
        public ScrollRect scroll;
        public GameObject bottomNavigation;
        public TMP_Text title;
        public TMP_Text itemName;
        public TMP_Text gradeLabel;
        public TMP_Text levelLabel;
        public TMP_Text enhancementLabel;
        public TMP_Text selectedEnhancement;
        public TMP_Text lockButtonLabel;
        public TMP_Text optionsLabel;
        public TMP_Text emptyLabel;
        public TMP_Text sortLabel;
        public TMP_Text equipLabel;
        public Image selectedFrame;
        public Image selectedIcon;
        public GameObject selectedLockBadge;
        public Button equipButton;
        public Button removeButton;
        public Button sortButton;
        public Button lockButton;
        public Button[] categoryButtons;
        public Image[] categoryBackgrounds;
        public ItemName[] itemNames;
        public OptionName[] optionNames;

        private static readonly string[] SlotIds =
            { "Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand" };
        private static readonly string[] SlotNames =
            { "무기", "투구", "장갑", "신발", "목걸이", "갑옷", "반지", "보조무기" };
        private readonly List<EquipmentInventoryCellView> cells = new List<EquipmentInventoryCellView>();
        private List<DragonBreederEquipment> visibleItems = new List<DragonBreederEquipment>();
        private DragonBreederEquipment selected;
        private int slotIndex;
        private bool sortByLevel;
        private bool lockPending;
        private DragonBreederPlayerDataService subscribedService;
        private Action<DragonBreederEquipment> forgeSelection;
        private Action forgeRemoval;
        private string forgeRegisteredId;
        private Func<DragonBreederEquipment, bool> forgeCanSelect;
        private string forgeHeading, forgeHint;
        private bool forgeOptionSort;
        private bool multiSelection;
        private readonly HashSet<string> checkedIds = new HashSet<string>(StringComparer.Ordinal);
        private int multiPage, multiFilteredCount;
        public event Action MultiSelectionChanged;
        public event Action MultiViewChanged;
        public string[] CheckedInstanceIds => checkedIds.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        internal bool IsEquipmentChecked(string instanceId) =>
            !string.IsNullOrEmpty(instanceId) && checkedIds.Contains(instanceId);
        public int MultiPageIndex => multiPage;
        private const int SalePageSize = 12;
        public int MultiPageCount => Mathf.Max(1, (multiFilteredCount + SalePageSize - 1) / SalePageSize);
        public int MultiItemCount => multiFilteredCount;
        public bool HasSelectableMultiPageItems => multiSelection && salePage.Any(CanCheckSale);
        public bool IsMultiPageSelected => HasSelectableMultiPageItems &&
            salePage.Where(CanCheckSale).All(IsSaleChecked);

        private void Awake()
        {
            if (GetComponentInParent<ForgeSellPanel>() != null) BindSaleResourceFilters();
            if (sortButton != null) sortButton.onClick.AddListener(() => { sortByLevel = !sortByLevel; Populate(); });
            if (lockButton != null) lockButton.onClick.AddListener(ToggleLock);
            if (equipButton != null) equipButton.onClick.AddListener(ApplySelection);
            if (removeButton != null) removeButton.onClick.AddListener(RemoveSelection);
            WireForgeAction("EnhanceAction", 0);
            WireForgeAction("EnchantAction", 1);
            WireForgeAction("UpgradeAction", 2);
            if (categoryButtons == null) return;
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                int index = i;
                if (categoryButtons[i] != null) categoryButtons[i].onClick.AddListener(() => SetSlot(index));
            }
        }

        private void WireForgeAction(string name, int tab)
        {
            var button = transform.Find(name)?.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(() => OpenForgeTab(tab));
        }

        private void OpenForgeTab(int tab)
        {
            if (forgeSelection != null || multiSelection ||
                DragonBreederPlayerDataService.Instance?.IsLoadoutCommitPending == true) return;
            var forge = GetComponentInParent<Canvas>()?.rootCanvas.GetComponentInChildren<ForgeScreenController>(true);
            if (forge == null) return;
            gameObject.SetActive(false);
            forge.Open();
            forge.SelectTab(tab);
        }

        public void Open(int index)
        {
            multiSelection = false;
            forgeSelection = null;
            forgeRemoval = null;
            forgeRegisteredId = null;
            forgeCanSelect = null;
            forgeHeading = forgeHint = null;
            forgeOptionSort = false;
            if (sortButton != null) sortButton.interactable = true;
            sortByLevel = false;
            SetActionVisibility(false);
            SetSlot(index);
            gameObject.SetActive(true);
            if (bottomNavigation != null) bottomNavigation.SetActive(true);
        }

        public void OpenForForge(Action<DragonBreederEquipment> onSelected)
            => OpenForForge(onSelected, null, null, null);

        public void OpenForForge(Action<DragonBreederEquipment> onSelected,
            Func<DragonBreederEquipment, bool> canSelect, string heading, string hint,
            bool orderByOptionCount = false, Action onRemoved = null, string registeredInstanceId = null)
        {
            multiSelection = false;
            forgeSelection = onSelected;
            forgeRemoval = onRemoved;
            forgeRegisteredId = registeredInstanceId;
            selected = DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(registeredInstanceId);
            forgeCanSelect = canSelect;
            forgeHeading = heading;
            forgeHint = hint;
            forgeOptionSort = orderByOptionCount;
            if (sortButton != null) sortButton.interactable = !orderByOptionCount;
            sortByLevel = false;
            SetActionVisibility(true);
            SetSlot(0);
            gameObject.SetActive(true);
        }

        private void SetActionVisibility(bool forForge)
        {
            if (equipButton != null) equipButton.gameObject.SetActive(true);
            if (removeButton != null) removeButton.gameObject.SetActive(true);
            if (lockButton != null) lockButton.gameObject.SetActive(!forForge);
            if (forForge)
                foreach (string action in new[] { "EnhanceAction", "EnchantAction", "UpgradeAction" })
                {
                    Transform button = transform.Find(action);
                    if (button != null) button.gameObject.SetActive(false);
                }
        }

        private void ApplySelection()
        {
            if (multiSelection) return;
            var current = DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(selected?.instanceId);
            if (!CanCheck(current)) { Populate(); return; }
            if (forgeSelection == null) { ChangeLoadout(current); return; }
            forgeSelection(current);
            gameObject.SetActive(false);
        }

        private void RemoveSelection()
        {
            if (multiSelection) return;
            if (forgeSelection == null) { ChangeLoadout(null); return; }
            if (forgeRemoval == null || string.IsNullOrEmpty(forgeRegisteredId)) return;
            forgeRemoval();
            gameObject.SetActive(false);
        }

        public void RefreshAvailability() => Populate();

        // Used by the forge sale list; the character and other forge selectors
        // keep their existing single-selection behavior.
        public void OpenForMultiSelect(Func<DragonBreederEquipment, bool> canSelect)
        {
            multiSelection = true;
            forgeSelection = null;
            forgeRemoval = null;
            forgeRegisteredId = null;
            forgeCanSelect = canSelect;
            forgeHeading = "판매 아이템 선택";
            forgeHint = "판매할 장비·광물·알을 선택하세요";
            forgeOptionSort = false;
            if (sortButton != null) sortButton.interactable = true;
            multiPage = 0;
            if (title != null) title.text = forgeHeading;
            Populate();
            gameObject.SetActive(true);
            foreach (Button action in new[] { equipButton, removeButton, lockButton })
                if (action != null) action.gameObject.SetActive(false);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        public void ChangeMultiPage(int delta)
        {
            if (!multiSelection) return;
            int next = Mathf.Clamp(multiPage + delta, 0, MultiPageCount - 1);
            if (next == multiPage) return;
            multiPage = next;
            RenderSalePage();
            MultiViewChanged?.Invoke();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        public void SelectMultiPage()
        {
            if (!multiSelection) return;
            bool clearPage = IsMultiPageSelected;
            foreach (ForgeSaleItem item in salePage)
                if (CanCheckSale(item))
                {
                    SetSaleChecked(item, !clearPage);
                }
            PopulateSelection();
            MultiSelectionChanged?.Invoke();
        }

        public void ClearMultiSelection()
        {
            if (!multiSelection) return;
            checkedIds.Clear();
            checkedResources.Clear();
            PopulateSelection();
            MultiSelectionChanged?.Invoke();
        }

        private bool CanCheck(DragonBreederEquipment item) => item != null &&
            !string.IsNullOrEmpty(item.instanceId) &&
            (!(forgeSelection != null || multiSelection) || !item.locked) &&
            (forgeSelection != null || multiSelection || CharacterEquipmentRules.CanEquip(item,
                DragonBreederPlayerDataService.Instance?.Data?.Profile?.activeClassId, slotIndex)) &&
            (forgeCanSelect == null || forgeCanSelect(item));

        private void OnEnable()
        {
            subscribedService = DragonBreederPlayerDataService.Instance;
            if (subscribedService != null) subscribedService.DataChanged += Populate;
        }

        private void OnDisable()
        {
            if (subscribedService != null) subscribedService.DataChanged -= Populate;
            subscribedService = null;
            if (Application.isPlaying && bottomNavigation != null) bottomNavigation.SetActive(true);
        }

        private void SetSlot(int index)
        {
            multiPage = 0;
            slotIndex = Mathf.Clamp(index, 0, SlotIds.Length - 1);
            if (multiSelection)
            {
                saleItemType = ForgeSaleItemType.Equipment;
                saleEquipmentSlot = slotIndex;
            }
            if (title != null) title.text = forgeHeading ?? SlotNames[slotIndex] + " 선택";
            for (int i = 0; i < categoryBackgrounds.Length; i++)
                if (categoryBackgrounds[i] != null)
                    AuthoredGraphicStates.Apply(categoryBackgrounds[i], i == slotIndex ? "Selected" : null);
            Populate();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        private void Populate()
        {
            if (content == null || cellPrefab == null) return;
            SynchronizeCellPool();
            if (multiSelection) { PopulateSaleInventory(); return; }
            DragonBreederPlayerData data = DragonBreederPlayerDataService.Instance?.Data;
            IEnumerable<DragonBreederEquipment> all = data?.EquipmentItems() ?? Enumerable.Empty<DragonBreederEquipment>();
            IEnumerable<DragonBreederEquipment> filtered = all.Where(item =>
                string.Equals(CharacterUiIconCatalog.CanonicalEquipmentSlot(item.equipmentSlot),
                    SlotIds[slotIndex], StringComparison.OrdinalIgnoreCase));
            visibleItems = (forgeOptionSort
                ? filtered.OrderBy(item => item.options?.Length ?? 0).ThenBy(item => item.instanceId, StringComparer.Ordinal)
                : sortByLevel
                ? filtered.OrderByDescending(item => Level(item)).ThenByDescending(item => Rank(item.grade))
                : filtered.OrderByDescending(item => Rank(item.grade)).ThenByDescending(item => Level(item)))
                .ThenBy(item => item.instanceId, StringComparer.Ordinal).ToList();
            if (sortLabel != null) sortLabel.text = forgeOptionSort ? "옵션 적은 순" : sortByLevel ? "레벨순" : "등급순";
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(visibleItems.Count == 0);
            string[] equippedIds = data?.ActiveLoadout()?.equipmentIds;
            string equippedId = equippedIds != null && slotIndex < equippedIds.Length ? equippedIds[slotIndex] : null;
            selected = visibleItems.FirstOrDefault(item => item.instanceId == selected?.instanceId) ??
                (forgeSelection == null ? visibleItems.FirstOrDefault(item => item.instanceId == equippedId) : null);
            if (selected != null && !CanCheck(selected)) selected = null;
            if (virtualGrid == null) virtualGrid = new InventoryVirtualGrid((RectTransform)content, scroll);
            virtualGrid.Configure(visibleItems.Count, RenderVirtualCells);
        }

        private InventoryVirtualGrid virtualGrid;
        private void RenderVirtualCells()
        {
            while (cells.Count < virtualGrid.PoolSize) cells.Add(Instantiate(cellPrefab, content));
            for (int i = 0; i < cells.Count; i++)
            {
                EquipmentInventoryCellView cell = cells[i];
                bool show = virtualGrid.First + i < visibleItems.Count && i < virtualGrid.PoolSize;
                cell.gameObject.SetActive(show);
                if (!show) continue;
                virtualGrid.Position(i, (RectTransform)cell.transform);
                cell.button.onClick.RemoveAllListeners();
                DragonBreederEquipment item = visibleItems[virtualGrid.First + i];
                bool available = CanCheck(item);
                cell.button.interactable = available;
                CanvasGroup group = cell.GetComponent<CanvasGroup>();
                if (group == null && (!available || forgeCanSelect != null)) group = cell.gameObject.AddComponent<CanvasGroup>();
                if (group != null) group.alpha = available ? 1f : 0.35f;
                cell.Set(Frame(item.grade), Icon(item), "+" + Level(item),
                    selected != null && item.instanceId == selected.instanceId, item.locked, item.grade);
                cell.button.onClick.AddListener(() =>
                {
                    var current = DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(item.instanceId);
                    if (!CanCheck(current)) { Populate(); return; }
                    selected = current;
                    PopulateSelection();
                });
            }
            PopulateSelection();
        }

        private void SynchronizeCellPool()
        {
            // Forge popups clone the live character popup, including its existing
            // cells. The private pool is not serialized into the clone. Adopt the
            // copied cells before growing the pool, including when opened before Awake.
            cells.RemoveAll(cell => cell == null || cell.transform.parent != content);
            foreach (Transform child in content)
            {
                EquipmentInventoryCellView cell = child.GetComponent<EquipmentInventoryCellView>();
                if (cell != null && !cells.Contains(cell)) cells.Add(cell);
            }
        }

        private void PopulateSelection()
        {
            if (multiSelection) { PopulateSaleSelection(); return; }
            for (int i = 0; i < cells.Count; i++)
                if (cells[i].gameObject.activeSelf && virtualGrid != null && virtualGrid.First + i < visibleItems.Count)
                {
                    var item = visibleItems[virtualGrid.First + i];
                    cells[i].HideSaleIndicator();
                    if (cells[i].selectedBadge != null)
                        cells[i].selectedBadge.SetActive(selected != null && item.instanceId == selected.instanceId);
                }
            if (selectedFrame != null) GradeSlotAppearance.BindFrame(selectedFrame, selected == null ? emptyFrame : Frame(selected.grade));
            GradeEffectController.Apply(selectedFrame, selected?.grade, selected != null);
            if (selectedEnhancement != null) selectedEnhancement.text = selected == null ? "" : "+" + Level(selected);
            if (selectedLockBadge != null) selectedLockBadge.SetActive(selected != null && selected.locked);
            if (selectedIcon != null)
            {
                selectedIcon.sprite = selected == null ? null : Icon(selected);
                selectedIcon.enabled = selectedIcon.sprite != null;
            }
            if (itemName != null) itemName.text = selected == null ? "장비 없음" : DisplayName(selected);
            if (gradeLabel != null) gradeLabel.text = selected == null ? "" : selected.grade + "등급";
            if (levelLabel != null) levelLabel.text = selected == null ? "" : "강화 +" + Level(selected);
            if (enhancementLabel != null) enhancementLabel.text = selected == null ? "" :
                selected.locked ? "잠금" : "보유 장비";
            if (optionsLabel != null) optionsLabel.text = selected == null
                ? forgeHint ?? "선택 가능한 장비가 없습니다" : Options(selected);
            if (lockButtonLabel != null) lockButtonLabel.text = selected != null && selected.locked ? "해제" : "잠금";
            if (lockButton != null) lockButton.interactable = selected != null && !lockPending;
            string[] equippedIds = DragonBreederPlayerDataService.Instance?.Data?.ActiveLoadout()?.equipmentIds;
            string equippedId = equippedIds != null && slotIndex < equippedIds.Length ? equippedIds[slotIndex] : null;
            bool saving = DragonBreederPlayerDataService.Instance?.IsLoadoutCommitPending ?? false;
            if (forgeSelection != null)
            {
                var current = DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(selected?.instanceId);
                if (equipButton != null) equipButton.interactable = CanCheck(current) && current.instanceId != forgeRegisteredId;
                if (removeButton != null) removeButton.interactable = forgeRemoval != null && !string.IsNullOrEmpty(forgeRegisteredId);
                if (equipLabel != null) equipLabel.text = current != null && current.instanceId == forgeRegisteredId ? "등록됨" : "등록";
                TMP_Text removeLabel = removeButton?.GetComponentInChildren<TMP_Text>(true);
                if (removeLabel != null) removeLabel.text = "해제";
                return;
            }
            if (equipButton != null) equipButton.interactable = CanCheck(selected) && !saving && selected.instanceId != equippedId;
            if (removeButton != null) removeButton.interactable = !saving && !string.IsNullOrEmpty(equippedId);
            if (equipLabel != null) equipLabel.text = selected != null && selected.instanceId == equippedId ? "장착 중" : "장착";
        }

        private bool IsEquipped(string instanceId)
        {
            var data = DragonBreederPlayerDataService.Instance?.Data;
            foreach (var loadout in data?.Loadout?.entries ?? Array.Empty<DragonBreederLoadoutEntry>())
                if (loadout?.equipmentIds != null && Array.IndexOf(loadout.equipmentIds, instanceId) >= 0) return true;
            return Array.IndexOf(data?.ActiveLoadout()?.equipmentIds ?? Array.Empty<string>(), instanceId) >= 0;
        }

        private void ChangeLoadout(DragonBreederEquipment item)
        {
            DragonBreederPlayerDataService service = DragonBreederPlayerDataService.Instance;
            if (service == null || !service.PreviewLoadoutSlot("equipment", slotIndex, item?.instanceId)) return;
            selected = item;
            Populate();
        }

        private void ToggleLock()
        {
            DragonBreederPlayerDataService service = DragonBreederPlayerDataService.Instance;
            if (lockPending || selected == null || service?.Data == null) return;
            string instanceId = selected.instanceId;
            string pageKey = service.Data.FindEquipmentPageKey(instanceId);
            if (string.IsNullOrEmpty(pageKey)) return;
            lockPending = true;
            if (lockButton != null) lockButton.interactable = false;
            service.SetEquipmentLocked(pageKey, instanceId, !selected.locked, result =>
            {
                lockPending = false;
                if (!result.ok) Debug.LogWarning("Equipment lock failed: " + result.code);
                Populate();
            });
        }

        public string DisplayName(DragonBreederEquipment item)
        {
            string key = CharacterUiIconCatalog.CanonicalEquipmentType(item.itemType) + "_" + item.grade;
            foreach (ItemName entry in itemNames ?? Array.Empty<ItemName>())
                if (string.Equals(entry.id, key, StringComparison.OrdinalIgnoreCase)) return entry.name;
            return item.itemType + " · " + item.grade;
        }

        private string Options(DragonBreederEquipment item)
        {
            if (item.options == null || item.options.Length == 0) return "옵션 없음";
            var lines = new List<string>();
            foreach (DragonBreederEquipmentOption option in item.options)
            {
                if (option == null) continue;
                string name = option.id;
                string unit = "";
                foreach (OptionName entry in optionNames ?? Array.Empty<OptionName>())
                    if (entry.id == option.id) { name = entry.name; unit = entry.unit; break; }
                lines.Add(name + "  +" + option.value + unit);
            }
            return lines.Count == 0 ? "옵션 없음" : string.Join("\n", lines);
        }

        private Sprite Icon(DragonBreederEquipment item)
        {
            if (icons == null) return null;
            return icons.EquipmentFor(item.itemType, item.grade);
        }

        private Sprite Frame(string grade)
        {
            return emptyFrame;
        }

        private static int Rank(string grade) => grade?.ToUpperInvariant() switch
        {
            "D" => 0, "C" => 1, "B" => 2, "A" => 3, "S" => 4, _ => -1
        };

        private static int Level(DragonBreederEquipment item) =>
            int.TryParse(item?.enhancementLevel, out int value) ? value : 0;
    }
}
