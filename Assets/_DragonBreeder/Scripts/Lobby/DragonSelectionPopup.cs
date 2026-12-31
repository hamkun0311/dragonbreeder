using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class DragonSelectionPopup : MonoBehaviour
    {
        [Serializable] public struct DragonName { public string id; public string name; }

        public CharacterUiIconCatalog icons;
        public Sprite[] gradeFrames;
        public Sprite emptyFrame;
        public EquipmentInventoryCellView cellPrefab;
        public RectTransform content;
        public ScrollRect scroll;
        public GameObject bottomNavigation;
        public TMP_Text title, itemName, gradeLabel, levelLabel, stageLabel, optionsLabel;
        public TMP_Text sortLabel, equipLabel;
        public TMP_Text emptyLabel;
        public TMP_Text[] skillLabels;
        public Image selectedFrame, selectedIcon;
        public Button equipButton, removeButton, sortButton;
        public Button[] stageButtons;
        public Image[] stageBackgrounds;
        public Color stageIdleColor = Color.white;
        public Color stageSelectedColor = new Color(.5f, .87f, 1f);
        public DragonName[] dragonNames;

        private readonly List<EquipmentInventoryCellView> cells = new List<EquipmentInventoryCellView>();
        private List<DragonBreederDragon> visible = new List<DragonBreederDragon>();
        private DragonBreederDragon selected;
        private DragonBreederPlayerDataService subscribedService;
        private int slotIndex;
        private int stageFilter = -1;
        private bool sortByLevel;
        private Action<DragonBreederDragon> selectionCallback;
        private Predicate<DragonBreederDragon> selectionFilter;
        private string selectionTitle;
        private Action removalCallback;
        private string registeredSelectionId;
        private static readonly string[] StageIds = { "baby", "child", "adult" };
        private static readonly string[] StageNames = { "유아기", "성장기", "완전체" };

        private void Awake()
        {
            if (emptyLabel == null)
                emptyLabel = transform.Find("Viewport/Empty")?.GetComponent<TMP_Text>();
            if (emptyLabel != null) emptyLabel.text = "해당 단계의 드래곤이 없습니다";
            if (sortButton != null) sortButton.onClick.AddListener(() => { sortByLevel = !sortByLevel; Populate(); });
            if (equipButton != null) equipButton.onClick.AddListener(() => ChangeLoadout(selected));
            if (removeButton != null) removeButton.onClick.AddListener(RemoveSelection);
            WireNestAction("EnhanceAction", 0);
            WireNestAction("EnchantAction", 3);
            WireNestAction("UpgradeAction", 1);
            for (int i = 0; i < (stageButtons?.Length ?? 0); i++)
            {
                int index = i;
                if (stageButtons[i] != null) stageButtons[i].onClick.AddListener(() =>
                {
                    stageFilter = stageFilter == index ? -1 : index;
                    Populate();
                    if (scroll != null) scroll.verticalNormalizedPosition = 1f;
                });
            }
        }

        public void Open(int index)
        {
            selectionCallback = null;
            selectionFilter = null;
            removalCallback = null;
            registeredSelectionId = null;
            if (removeButton != null) removeButton.gameObject.SetActive(true);
            SetNestActionsVisible(true);
            slotIndex = Mathf.Clamp(index, 0, 2);
            stageFilter = -1;
            sortByLevel = false;
            gameObject.SetActive(true);
            if (bottomNavigation != null) bottomNavigation.SetActive(true);
            Populate();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        // A nest selection is independent of the character's loadout draft.
        public void OpenForSelection(string heading, string selectedId,
            Action<DragonBreederDragon> onSelected, Predicate<DragonBreederDragon> filter = null, Action onRemoved = null)
        {
            selectionCallback = onSelected ?? throw new ArgumentNullException(nameof(onSelected));
            selectionFilter = filter;
            selectionTitle = heading;
            removalCallback = onRemoved;
            registeredSelectionId = selectedId;
            stageFilter = -1;
            sortByLevel = false;
            selected = DragonBreederPlayerDataService.Instance?.Data?.FindDragon(selectedId);
            if (removeButton != null) removeButton.gameObject.SetActive(onRemoved != null);
            SetNestActionsVisible(false);
            gameObject.SetActive(true);
            Populate();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        private void OnEnable()
        {
            subscribedService = DragonBreederPlayerDataService.Instance;
            if (subscribedService != null) subscribedService.DataChanged += Populate;
        }

        private void OnDisable()
        {
            if (subscribedService != null) subscribedService.DataChanged -= Populate;
            subscribedService = null;
            selectionCallback = null;
            selectionFilter = null;
            removalCallback = null;
            registeredSelectionId = null;
            if (Application.isPlaying && bottomNavigation != null) bottomNavigation.SetActive(true);
        }

        private void Populate()
        {
            if (content == null || cellPrefab == null) return;
            // A live source popup can already contain populated cells when cloned.
            cells.RemoveAll(cell => cell == null || cell.transform.parent != content);
            foreach (Transform child in content)
            {
                var cell = child.GetComponent<EquipmentInventoryCellView>();
                if (cell != null && !cells.Contains(cell)) cells.Add(cell);
            }
            DragonBreederPlayerData data = DragonBreederPlayerDataService.Instance?.Data;
            IEnumerable<DragonBreederDragon> all = data?.DragonItems() ?? Enumerable.Empty<DragonBreederDragon>();
            all = all.Where(item => stageFilter < 0 || Stage(item) == StageIds[stageFilter]);
            if (selectionFilter != null) all = all.Where(item => selectionFilter(item));
            else if (selectionCallback == null)
                all = all.Where(item => !DragonUsage.InQuest(item.instanceId) && !DragonUsage.InNest(item.instanceId));
            visible = (sortByLevel
                ? all.OrderByDescending(Level).ThenByDescending(item => Rank(item.grade))
                : all.OrderByDescending(item => Rank(item.grade)).ThenByDescending(Level))
                .ThenBy(item => item.instanceId, StringComparer.Ordinal).ToList();
            if (title != null) title.text = selectionCallback != null ? selectionTitle : "드래곤 선택";
            if (sortLabel != null) sortLabel.text = sortByLevel ? "레벨순" : "등급순";
            for (int i = 0; i < (stageBackgrounds?.Length ?? 0); i++)
                if (stageBackgrounds[i] != null)
                    AuthoredGraphicStates.Apply(stageBackgrounds[i], i == stageFilter ? "Selected" : null);
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(visible.Count == 0);

            string[] equipped = data?.ActiveLoadout()?.dragonIds;
            string equippedId = equipped != null && slotIndex < equipped.Length ? equipped[slotIndex] : null;
            selected = visible.FirstOrDefault(item => item.instanceId == selected?.instanceId) ??
                (selectionCallback == null ? visible.FirstOrDefault(item => item.instanceId == equippedId) : null);
            if (virtualGrid == null) virtualGrid = new InventoryVirtualGrid((RectTransform)content, scroll);
            virtualGrid.Configure(visible.Count, RenderVirtualCells);
        }

        private InventoryVirtualGrid virtualGrid;
        private void RenderVirtualCells()
        {
            while (cells.Count < virtualGrid.PoolSize) cells.Add(Instantiate(cellPrefab, content));
            for (int i = 0; i < cells.Count; i++)
            {
                EquipmentInventoryCellView cell = cells[i];
                cell.gameObject.SetActive(virtualGrid.First + i < visible.Count && i < virtualGrid.PoolSize);
                if (!cell.gameObject.activeSelf) continue;
                virtualGrid.Position(i, (RectTransform)cell.transform);
                cell.button.onClick.RemoveAllListeners();
                DragonBreederDragon item = visible[virtualGrid.First + i];
                cell.Set(Frame(item.grade), Icon(item), "Lv." + Level(item),
                    selected != null && selected.instanceId == item.instanceId, item.locked, item.grade);
                cell.button.onClick.AddListener(() => { selected = item; PopulateSelection(); });
            }
            PopulateSelection();
        }

        private void PopulateSelection()
        {
            for (int i = 0; i < cells.Count; i++)
                if (cells[i].gameObject.activeSelf && cells[i].selectedBadge != null)
                    cells[i].selectedBadge.SetActive(selected != null && virtualGrid.First + i < visible.Count &&
                        visible[virtualGrid.First + i].instanceId == selected.instanceId);
            if (selectedFrame != null) GradeSlotAppearance.BindFrame(selectedFrame, selected == null ? emptyFrame : Frame(selected.grade));
            GradeEffectController.Apply(selectedFrame, selected?.grade, selected != null);
            if (selectedIcon != null)
            {
                selectedIcon.sprite = selected == null ? null : Icon(selected);
                selectedIcon.enabled = selectedIcon.sprite != null;
            }
            if (itemName != null) itemName.text = selected == null ? "드래곤 없음" : DisplayName(selected);
            if (gradeLabel != null) gradeLabel.text = selected == null ? "" : selected.grade + "등급";
            if (levelLabel != null) levelLabel.text = selected == null ? "" : "Lv." + Level(selected);
            if (stageLabel != null) stageLabel.text = selected == null ? "" : StageNames[Array.IndexOf(StageIds, Stage(selected))];
            if (optionsLabel != null) optionsLabel.text = selected == null ? "드래곤을 선택하세요" : "보유 스킬 · " + DragonSkillText.Effect(selected);
            var skills = DragonSkillText.Skills(selected);
            for (int i = 0; i < (skillLabels?.Length ?? 0); i++)
                if (skillLabels[i] != null) skillLabels[i].text = i < skills.Length ? DragonSkillText.Name(skills[i]) + " " + DragonSkillText.EffectivePercent(selected, skills[i]).ToString("N0") + "%" : "—";
            string[] equipped = DragonBreederPlayerDataService.Instance?.Data?.ActiveLoadout()?.dragonIds;
            string equippedId = equipped != null && slotIndex < equipped.Length ? equipped[slotIndex] : null;
            bool saving = DragonBreederPlayerDataService.Instance?.IsLoadoutCommitPending ?? false;
            foreach (string name in new[] { "EnhanceAction", "EnchantAction", "UpgradeAction" })
            {
                var action = transform.Find(name)?.GetComponent<Button>();
                if (action != null) action.interactable = selectionCallback == null && !saving;
            }
            if (equipButton != null) equipButton.interactable = selected != null && !saving && selected.instanceId != equippedId;
            if (removeButton != null) removeButton.interactable = !saving && !string.IsNullOrEmpty(equippedId);
            if (equipLabel != null) equipLabel.text = selected != null && selected.instanceId == equippedId ? "출전 중" : "출전";
            if (selectionCallback != null)
            {
                var current = DragonBreederPlayerDataService.Instance?.Data?.FindDragon(selected?.instanceId);
                if (equipButton != null) equipButton.interactable = current != null &&
                    (selectionFilter == null || selectionFilter(current));
                if (equipLabel != null) equipLabel.text = "선택";
                if (removeButton != null)
                    removeButton.interactable = removalCallback != null && !string.IsNullOrEmpty(registeredSelectionId);
            }
        }

        private void SetNestActionsVisible(bool visible)
        {
            foreach (string name in new[] { "EnhanceAction", "EnchantAction", "UpgradeAction" })
            {
                var action = transform.Find(name);
                if (action != null) action.gameObject.SetActive(visible);
            }
        }

        private void WireNestAction(string name, int tab)
        {
            var button = transform.Find(name)?.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(() => OpenNestTab(tab));
        }

        private void OpenNestTab(int tab)
        {
            // Nest pickers only register/remove their current target. Shortcuts
            // belong to the character picker and never change dragon ownership.
            if (selectionCallback != null || DragonBreederPlayerDataService.Instance?.IsLoadoutCommitPending == true) return;
            var nest = GetComponentInParent<Canvas>()?.rootCanvas.GetComponentInChildren<NestScreenController>(true);
            if (nest == null) return;
            gameObject.SetActive(false);
            nest.Open();
            nest.SelectTab(tab);
        }

        private void RemoveSelection()
        {
            if (selectionCallback == null) { ChangeLoadout(null); return; }
            if (removalCallback == null || string.IsNullOrEmpty(registeredSelectionId)) return;
            Action callback = removalCallback;
            gameObject.SetActive(false);
            callback();
        }

        private void ChangeLoadout(DragonBreederDragon dragon)
        {
            if (selectionCallback != null)
            {
                dragon = DragonBreederPlayerDataService.Instance?.Data?.FindDragon(dragon?.instanceId);
                if (dragon == null || selectionFilter != null && !selectionFilter(dragon)) return;
                Action<DragonBreederDragon> callback = selectionCallback;
                gameObject.SetActive(false);
                callback(dragon);
                return;
            }
            DragonBreederPlayerDataService service = DragonBreederPlayerDataService.Instance;
            if (service == null || !service.PreviewLoadoutSlot("dragon", slotIndex, dragon?.instanceId)) return;
            selected = dragon;
            Populate();
        }

        public string DisplayName(DragonBreederDragon dragon)
        {
            foreach (DragonName entry in dragonNames ?? Array.Empty<DragonName>())
                if (CharacterUiIconCatalog.DragonKey(entry.id) == CharacterUiIconCatalog.DragonKey(dragon.speciesId + "_" + Stage(dragon))) return entry.name;
            return dragon.speciesId;
        }

        private Sprite Icon(DragonBreederDragon dragon) =>
            icons == null ? null : icons.Dragon(dragon.speciesId + "_" + Stage(dragon));

        private Sprite Frame(string grade)
        {
            return emptyFrame;
        }

        private static int Level(DragonBreederDragon dragon) =>
            int.TryParse(dragon?.level, out int level) ? level : 0;

        private static string Stage(DragonBreederDragon dragon) =>
            Level(dragon) <= 30 ? "baby" : Level(dragon) <= 70 ? "child" : "adult";

        private static int Rank(string grade) => grade?.ToUpperInvariant() switch
        {
            "D" => 0, "C" => 1, "B" => 2, "A" => 3, "S" => 4, _ => -1
        };
    }
}
