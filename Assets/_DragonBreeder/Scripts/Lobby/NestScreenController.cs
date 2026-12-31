using System;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed partial class NestScreenController : MonoBehaviour
    {
        public GameObject screen, nestBackground;
        public ForgeScreenController forge;
        public CharacterScreenController character;
        public DragonSelectionPopup popupSource;
        public CharacterUiIconCatalog icons;
        public Sprite[] gradeFrames;
        public Sprite emptyFrame, tabSprite, selectedTabSprite;
        public Sprite breederStandard, breederSuccess, breederFail;
        private readonly NpcOutcomePortrait portrait = new NpcOutcomePortrait();
        public Button[] tabs;
        public GameObject[] panels;
        public TMP_Text title, instruction;
        public TMP_Text skillGrowthInstruction;

        public int CurrentTab { get; private set; }
        private DragonSelectionPopup picker;
        private DragonBreederPlayerDataService subscribedService;
        private readonly string[] selectedIds = new string[5];
        private int eggGrade = -1;
        private string breedingChildId;
        private int selectedHatchSlot;
        private int selectionEpoch;
        public NestHatchResultView hatchResultView;
        public CollectionCatalog hatchCatalog;
        private static readonly string[] Grades = { "D", "C", "B", "A", "S" };
        private static readonly string[] Titles = { "드래곤 성장", "드래곤 교배", "순정 알 부화", "드래곤 융합" };

        private void Awake()
        {
            if (screen != null) screen.SetActive(false);
            if (nestBackground != null) nestBackground.SetActive(false);
            if (instruction != null) instruction.gameObject.SetActive(false);
            if (hatchResultView != null) hatchResultView.gameObject.SetActive(false);
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i].onClick.AddListener(() => SelectTab(index));
            }
            Wire(panels[0], "DragonSlot", () => ShowPicker(0));
            Wire(panels[1], "PrimarySlot", () => ShowPicker(1));
            Wire(panels[1], "SecondarySlot", () => ShowPicker(2));
            Wire(panels[3], "PrimarySlot", () => ShowPicker(3));
            Wire(panels[3], "SecondarySlot", () => ShowPicker(4));
            for (int i = 0; i < Grades.Length; i++)
            {
                int index = i;
                Wire(HatchEggRoot, "Egg_" + Grades[i], () => {
                    if (operationExecuting || SelectedHatchJob(Operations) != null) return;
                    eggGrade = index; CloseHatchEggPicker(); Refresh();
                });
            }
            Wire(screen, "Close", Close);
            Wire(panels[2], "Btn_ClearSelection", ClearEggSelection);
            WireOperationButtons();
        }

        private void Start()
        {
            // Register after the existing controllers' Awake navigation handlers.
            Wire(gameObject, "BottomNavigation/HitboxContainer/Btn_Nest", Open);
            foreach (string name in new[] { "Character", "Forge", "Quest", "Research", "Bestiary" })
                Wire(gameObject, "BottomNavigation/HitboxContainer/Btn_" + name, Close);
        }

        private void OnEnable()
        {
            subscribedService = DragonBreederPlayerDataService.Instance;
            if (subscribedService != null) subscribedService.DataChanged += Refresh;
        }

        private void OnDisable()
        {
            portrait.Clear(this);
            if (subscribedService != null) subscribedService.DataChanged -= Refresh;
            subscribedService = null;
        }

        private static void Wire(GameObject root, string path, UnityEngine.Events.UnityAction action)
        {
            Button button = root != null ? root.transform.Find(path)?.GetComponent<Button>() : null;
            if (button != null) button.onClick.AddListener(action);
        }

        public void Open()
        {
            LobbyPanelMessage.Reset(screen);
            forge.Close();
            character.Close();
            forge.lobbyContent.SetActive(false);
            forge.normalBackground.SetActive(false);
            nestBackground.SetActive(true);
            screen.SetActive(true);
            SelectTab(0);
        }

        public void Close()
        {
            if (screen == null || !screen.activeSelf) return;
            DragonBreeder.Backend.DragonBreederPlayerDataService.Instance?.FlushLocalChanges(menu: MenuUiKey.Nest);
            if (picker != null) picker.gameObject.SetActive(false);
            CloseHatchEggPicker();
            ClearNonHatchSelections();
            if (hatchResultView != null) hatchResultView.gameObject.SetActive(false);
            screen.SetActive(false);
            nestBackground.SetActive(false);
            bool forgeOpen = forge.screen != null && forge.screen.activeSelf;
            forge.normalBackground.SetActive(!forgeOpen);
            if (!forgeOpen && !character.panel.activeSelf) forge.lobbyContent.SetActive(true);
        }

        public void SelectTab(int index)
        {
            if (index < 0 || index >= panels.Length) return;
            if (CurrentTab != index) ClearNonHatchSelections();
            if (screen != null && screen.activeSelf && CurrentTab != index)
                DragonBreederPlayerDataService.Instance?.FlushLocalChanges(menu: MenuUiKey.Nest);
            if (picker != null) picker.gameObject.SetActive(false);
            CloseHatchEggPicker();
            CurrentTab = index;
            lastHatchPrompt = null;
            for (int i = 0; i < panels.Length; i++)
            {
                panels[i].SetActive(i == index);
                AuthoredGraphicStates.Apply(tabs[i].GetComponent<Image>(), i == index ? "Selected" : null);
            }
            screen.GetComponent<MenuTabPresentation>()?.Select(index);
            Refresh();
        }

        private void ShowPicker(int slot)
        {
            if (popupSource == null || operationExecuting) return;
            if ((slot == 1 || slot == 2) && Operations?.Jobs(NestOperationKind.Breeding).Length > 0) return;
            if (picker == null)
            {
                picker = MenuUiRegistry.For(this)?.dragon;
                if (picker == null) picker = Instantiate(popupSource, screen.transform);
                picker.name = "NestDragonPopup";
                Button close = picker.transform.Find("Close")?.GetComponent<Button>();
                if (close != null)
                {
                    close.onClick = new Button.ButtonClickedEvent();
                    close.onClick.AddListener(() => picker.gameObject.SetActive(false));
                }
            }
            string heading = slot == 0 ? "드래곤 선택" : slot <= 2 ? "드래곤 선택" : "드래곤 선택";
            picker.OpenForSelection(heading, selectedIds[slot], dragon =>
            {
                var current = DragonBreederPlayerDataService.Instance?.Data?.FindDragon(dragon?.instanceId);
                if (!CanSelect(slot, current)) { Refresh(); return; }
                selectedIds[slot] = current.instanceId;
                if (slot == 1 || slot == 2) breedingChildId = null;
                Array.Clear(skillPages, 0, skillPages.Length);
                // Changing a primary invalidates an incompatible secondary selection.
                if (slot == 1 && Dragon(2) != null && !CanSelect(2, Dragon(2))) selectedIds[2] = null;
                if (slot == 3 && Dragon(4) != null && !CanSelect(4, Dragon(4))) selectedIds[4] = null;
                Refresh();
            }, dragon => CanSelect(slot, dragon), () =>
            {
                selectedIds[slot] = null;
                Refresh();
            });
        }

        public void ClearEggSelection()
        {
            if (operationExecuting || SelectedHatchJob(Operations) != null) return;
            eggGrade = -1;
            Refresh();
        }

        private void ClearNonHatchSelections()
        {
            selectionEpoch++;
            Array.Clear(selectedIds, 0, selectedIds.Length);
            breedingChildId = null;
            Array.Clear(skillPages, 0, skillPages.Length);
            if (hatchResultView != null) hatchResultView.gameObject.SetActive(false);
        }

        private DragonBreederDragon Dragon(int slot) =>
            DragonBreederPlayerDataService.Instance?.Data?.FindDragon(selectedIds[slot]);

        public bool IsDragonRegistered(string id) => !string.IsNullOrEmpty(id) && Array.IndexOf(selectedIds, id) >= 0;

        private bool CanSelect(int slot, DragonBreederDragon dragon)
        {
            var data = DragonBreederPlayerDataService.Instance?.Data;
            dragon = data?.FindDragon(dragon?.instanceId);
            if (dragon == null || string.IsNullOrEmpty(dragon.instanceId)) return false;
            if (DragonUsage.InQuest(dragon.instanceId)) return false;
            if (Array.IndexOf(data.ActiveLoadout()?.dragonIds ?? Array.Empty<string>(), dragon.instanceId) >= 0) return false;
            foreach (var loadout in data.Loadout?.entries ?? Array.Empty<DragonBreederLoadoutEntry>())
                if (Array.IndexOf(loadout?.dragonIds ?? Array.Empty<string>(), dragon.instanceId) >= 0) return false;
            for (int i = 0; i < selectedIds.Length; i++)
                if (i != slot && selectedIds[i] == dragon.instanceId) return false;
            if (slot == 0) return true;
            if (dragon.locked) return false;
            int otherSlot = slot == 1 ? 2 : slot == 2 ? 1 : slot == 3 ? 4 : 3;
            if (dragon.instanceId == selectedIds[otherSlot]) return false;
            if (slot <= 2) return dragon.grade != "S" && (Dragon(otherSlot) == null || slot == 1 ||
                dragon.grade == Dragon(otherSlot).grade);
            if (Array.IndexOf(Grades, dragon.grade) < 0) return false;
            return slot == 3 || Dragon(3) == null || dragon.grade == Dragon(3).grade;
        }

        private void Refresh()
        {
            // Reconcile even while hidden: a loadout/inventory update may make a
            // previously registered dragon unavailable before the menu reopens.
            for (int i = 0; i < selectedIds.Length; i++)
                if (!string.IsNullOrEmpty(selectedIds[i]) && !CanSelect(i, Dragon(i))) selectedIds[i] = null;
            InvalidateOperationPreviews();
            if (screen == null || !screen.activeSelf) return;
            SetSlot(panels[0], "DragonSlot", Dragon(0));
            DragonBreederDragon dragon = Dragon(0);
            Text(panels[0], "DragonName", dragon == null ? "드래곤을 선택하세요" : DisplayName(dragon));
            Text(panels[0], "DragonElement", dragon == null ? "슬롯을 눌러 보유 드래곤 선택" :
                Element(dragon.speciesId) + " 속성  ·  " + dragon.grade + "등급");
            int.TryParse(dragon?.level, out int level);
            string stage = level <= 30 ? "유아기 (Lv.1~30)" : level <= 70 ? "성장기 (Lv.31~70)" : "완전체 (Lv.71~)";
            Text(panels[0], "DragonStage", dragon == null ? "성장 단계  —" : "성장 단계  " + stage);
            Text(panels[0], "LevelComparison", dragon == null ? "Lv. —    »    Lv. —" : "Lv. " + dragon.level + "    »    —");
            Text(panels[0], "GrowthProgressLabel", dragon == null ? "드래곤 선택 대기" : "현재 Lv. " + dragon.level);
            // Next stats remain blank until an authoritative stat curve is available.
            // The optional operations provider controls action quotes and execution.
            SetSlot(panels[1], "PrimarySlot", Dragon(1));
            SetSlot(panels[1], "SecondarySlot", Dragon(2));
            if (panels[1].transform.Find("ChildSlot") != null) {
                var child = DragonBreederPlayerDataService.Instance?.Data?.FindDragon(breedingChildId);
                SetSlot(panels[1], "ChildSlot", child);
                if (child == null) { Text(panels[1], "ChildSlot/Level", ""); Text(panels[1], "ChildSlot/Name", "교배 결과"); }
            }
            SetSlot(panels[3], "PrimarySlot", Dragon(3));
            SetSlot(panels[3], "SecondarySlot", Dragon(4));
            for (int i = 0; i < Grades.Length; i++)
            {
                string grade = Grades[i];
                SetEggSprite(HatchEggRoot.transform.Find("Egg_" + grade + "/Icon"), icons != null ? icons.EggFor(grade) : null);
                int count = (DragonBreederPlayerDataService.Instance?.Data?.Resources?.eggs ??
                    Array.Empty<DragonBreederResourceStack>()).Where(e => e != null && e.grade == grade).Sum(e => e.quantity);
                Text(HatchEggRoot, "Egg_" + grade + "/Count", count + "개");
                var button = HatchEggRoot.transform.Find("Egg_" + grade).GetComponent<Button>();
                button.interactable = count > 0;
            }
            SetEggSprite(panels[2].transform.Find("EggPreview"), eggGrade >= 0 && icons != null ? icons.EggFor(Grades[eggGrade]) : null);
            Text(panels[2], "EggSelection", eggGrade < 0 ? "부화할 알을 선택하세요" : Grades[eggGrade] + "등급 순정 알");
            Button clearEgg = panels[2].transform.Find("Btn_ClearSelection")?.GetComponent<Button>();
            if (clearEgg != null) clearEgg.interactable = eggGrade >= 0;
            RefreshOperationPreviews();
            RefreshSkillPreviews();
            RefreshNestJobs();
        }

        private static void SetEggSprite(Transform target, Sprite sprite)
        {
            if (target == null) return;
            var image = target.Find("EggSprite")?.GetComponent<Image>();
            var fallback = target.GetComponent<NestEggGraphic>();
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
            if (fallback != null) fallback.enabled = sprite == null;
        }

        private void SetSlot(GameObject panel, string path, DragonBreederDragon dragon)
        {
            Transform slot = panel.transform.Find(path);
            Image frame = slot.GetComponent<Image>();
            int rank = Array.IndexOf(Grades, dragon?.grade);
            GradeSlotAppearance.BindFrame(frame, emptyFrame);
            int.TryParse(dragon?.level, out int level);
            string stage = level <= 30 ? "baby" : level <= 70 ? "child" : "adult";
            Image icon = slot.Find("Icon").GetComponent<Image>();
            icon.sprite = dragon == null ? null : icons.Dragon(dragon.speciesId + "_" + stage);
            icon.enabled = icon.sprite != null;
            Text(panel, path + "/Level", dragon == null ? "+" : "Lv." + dragon.level);
            Text(panel, path + "/Name", dragon == null ? "선택" : DisplayName(dragon));
            GradeEffectController.Apply(frame, dragon?.grade, dragon != null, slot);
        }

        private string DisplayName(DragonBreederDragon dragon) => popupSource?.DisplayName(dragon) ?? dragon.speciesId;

        private static string Element(string id) => id switch
        {
            "fire" => "화염", "ice" => "얼음", "wind" => "바람", "earth" => "대지",
            "lightning" => "번개", "light" => "빛", "dark" => "어둠", "water" => "물",
            "silver" => "실버", "fog" => "안개", "gold" => "황금", "thunder" => "번개",
            "time" => "시간", _ => id
        };

        private static void Text(GameObject root, string path, string value)
        {
            TMP_Text label = root.transform.Find(path)?.GetComponent<TMP_Text>();
            if (label != null) label.text = value;
        }
    }
}
