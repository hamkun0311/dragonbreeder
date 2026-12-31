using System;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class CharacterScreenController : MonoBehaviour
    {
        public GameObject panel;
        public GameObject lobbyContent;
        public LobbyAnimationPreview lobbyPreview;
        public CharacterUiIconCatalog icons;
        public Sprite[] gradeFrames;
        public Sprite emptySlotFrame;
        public Sprite currentButton, ownedButton, unownedButton;
        public Image[] unlockGoldIcons = Array.Empty<Image>();
        private readonly string[] classes = { "warrior", "archer", "wizard", "priest" };
        private readonly string[] slots = { "Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand" };
        private Animator characterAnimator;
        private int selectedClass;
        private DragonBreederPlayerDataService subscribedService;
        private bool wasPanelVisible;
        private bool unlocking;

        private void OnEnable()
        {
            subscribedService = DragonBreederPlayerDataService.Instance;
            if (subscribedService != null) {
                subscribedService.DataChanged += OnDataChanged;
            }
        }

        private void OnDisable()
        {
            if (subscribedService != null) {
                subscribedService.DataChanged -= OnDataChanged;
            }
            subscribedService = null;
            var service = DragonBreederPlayerDataService.Instance;
            if (Application.isPlaying && wasPanelVisible && panel != null && !panel.activeInHierarchy && service != null && service.isActiveAndEnabled)
                service.StartCoroutine(ExitAfterDisable());
        }

        private System.Collections.IEnumerator ExitAfterDisable()
        {
            yield return null;
            if (this != null && wasPanelVisible && panel != null && !panel.activeInHierarchy)
                ExitCharacterScreen();
        }

        private void LateUpdate()
        {
            bool visible = panel != null && panel.activeInHierarchy && GetComponent<ShopScreenController>()?.IsOpen != true;
            if (wasPanelVisible && !visible)
                ExitCharacterScreen();
            else if (!wasPanelVisible && visible) {
                wasPanelVisible = true;
                DragonBreederPlayerDataService.Instance?.BeginCharacterEditing();
                Refresh();
            }
        }

        private void OnDataChanged()
        {
            int classIndex = Mathf.Max(0, Array.IndexOf(classes,
                DragonBreederPlayerDataService.Instance?.Data.Profile?.activeClassId));
            if (selectedClass != classIndex) ApplyClassPreview(classIndex);
            if (panel != null && panel.activeInHierarchy) Refresh();
        }

        private void ApplyClassPreview(int index)
        {
            selectedClass = index;
            if (lobbyPreview != null) lobbyPreview.SetClass(index);
            LobbyPortraitController portrait = FindFirstObjectByType<LobbyPortraitController>();
            if (portrait != null) portrait.SetClassIndex(index);
        }

        private void Awake()
        {
            characterAnimator = Find("CharacterIdle")?.GetComponent<Animator>();
            Button navigation = FindOutside("Btn_Character")?.GetComponent<Button>();
            if (navigation != null) navigation.onClick.AddListener(Open);
            Button close = Find("Close")?.GetComponent<Button>();
            if (close != null) close.onClick.AddListener(Close);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                Button card = Find("Card_" + i)?.GetComponent<Button>();
                if (card != null) card.onClick.AddListener(() => SelectClass(index));
            }
            for (int i = 0; i < 8; i++)
            {
                int index = i;
                Button slot = Find("Equipment_" + i)?.GetComponent<Button>();
                if (slot != null) slot.onClick.AddListener(() => ShowEquipmentPopup(index));
            }
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                Button slot = Find("Dragon_" + i)?.GetComponent<Button>();
                if (slot != null) slot.onClick.AddListener(() => ShowDragonPopup(index));
            }
            var attackUpgrade = UpgradeButton("Attack");
            var hpUpgrade = UpgradeButton("Hp");
            if (attackUpgrade != null) attackUpgrade.onClick.AddListener(() => TrainCharacter(true));
            if (hpUpgrade != null) hpUpgrade.onClick.AddListener(() => TrainCharacter(false));
            foreach (string name in new[] { "EquipmentPopup", "DragonPopup" })
            {
                GameObject popup = Find(name);
                Button button = FindIn(popup?.transform, "Close")?.GetComponent<Button>();
                if (button != null) button.onClick.AddListener(() => popup.SetActive(false));
            }
            if (panel != null) panel.SetActive(false);
            wasPanelVisible = false;
        }

        public void Open()
        {
            if (panel == null) return;
            panel.SetActive(true);
            DragonBreederPlayerDataService.Instance?.BeginCharacterEditing();
            wasPanelVisible = true;
            SetLobbyVisible(false);
            Refresh();
        }

        public void Close()
        {
            bool wasOpen = wasPanelVisible || panel != null && panel.activeInHierarchy;
            if (panel != null) panel.SetActive(false);
            SetLobbyVisible(true);
            if (wasOpen) ExitCharacterScreen();
        }

        private void ExitCharacterScreen()
        {
            wasPanelVisible = false;
            DragonBreederPlayerDataService service = DragonBreederPlayerDataService.Instance;
            if (service == null) return;
            service.EndCharacterEditing();
            if (service.IsLoadoutCommitPending) return;
            if (!service.HasCharacterScreenChanges) { service.FlushLocalChanges(menu: MenuUiKey.Character); return; }
            service.CommitCharacterScreenChanges(_ => OnDataChanged());
        }

        private void SetLobbyVisible(bool value)
        {
            if (lobbyContent != null) lobbyContent.SetActive(value);
        }

        private void SelectClass(int index)
        {
            DragonBreederPlayerDataService service = DragonBreederPlayerDataService.Instance;
            DragonBreederPlayerData data = service?.Data;
            if (data == null || service.IsLoadoutCommitPending || index == selectedClass) return;
            if (unlocking || !service.IsReady) return;
            bool owned = false;
            foreach (var character in data.Characters?.entries ?? Array.Empty<DragonBreederCharacter>())
                if (character?.classId == classes[index]) owned = true;
            if (!owned) { RequestUnlock(index); return; }
            service.PreviewActiveClass(index);
        }
        private void RequestUnlock(int index)
        {
            var service = DragonBreederPlayerDataService.Instance;
            if (service == null || !service.IsReady || service.Data.Gold < CharacterUnlockRules.GoldCost) return;
            var dialog = OperationDialog.GetOrCreate(this); if (dialog == null) return;
            string[] names = { "전사", "궁수", "마법사", "사제" };
            var anchor = FindIn(Find("Card_" + index)?.transform, "StateButton")?.GetComponent<RectTransform>();
            dialog.TryShowConfirmation(this, new OperationDialogRequest {
                title = "캐릭터 해금", details = names[index] + " 캐릭터를 해금합니다.",
                consumption = "골드 " + CharacterUnlockRules.GoldCost.ToString("N0"), confirmLabel = "해금",
                currencyOrigin = CurrencyFlow.Capture(anchor),
                canConfirm = () => panel.activeInHierarchy && !unlocking && service.IsReady && !service.IsLoadoutCommitPending &&
                    service.Data.Gold >= CharacterUnlockRules.GoldCost && !OwnsClass(service.Data, index),
                execute = done => {
                    unlocking = true; Refresh();
                    service.UnlockCharacter(index, result => {
                        if (this == null) return;
                        unlocking = false;
                        if (result?.ok == true && service.IsReady && panel.activeInHierarchy) service.PreviewActiveClass(index);
                        Refresh();
                        done(new OperationDialogResult { success = result?.ok == true,
                            title = result?.ok == true ? "캐릭터 해금 완료" : "캐릭터 해금 확인",
                            details = result?.ok == true ? names[index] + " 캐릭터를 사용할 수 있습니다." : result?.message ?? "해금 상태를 확인하지 못했습니다. 잠시 후 다시 확인해 주세요." });
                    });
                }
            });
        }
        private bool OwnsClass(DragonBreederPlayerData data, int index)
        {
            foreach (var character in data?.Characters?.entries ?? Array.Empty<DragonBreederCharacter>())
                if (character?.classId == classes[index]) return true;
            return false;
        }

        private void Refresh()
        {
            DragonBreederPlayerData data = DragonBreederPlayerDataService.Instance?.Data;
            selectedClass = Mathf.Max(0, Array.IndexOf(classes, data?.Profile?.activeClassId));
            if (lobbyPreview != null) lobbyPreview.PlayCharacterIdle(characterAnimator, selectedClass);
            for (int i = 0; i < 4; i++)
            {
                bool owned = false;
                foreach (DragonBreederCharacter character in data?.Characters?.entries ?? Array.Empty<DragonBreederCharacter>())
                    if (character != null && character.classId == classes[i]) owned = true;
                SetText("CardState_" + i, owned && i == selectedClass ? "사용 중" : owned ? "사용하기" : CharacterUnlockRules.GoldCost.ToString());
                GameObject card = Find("Card_" + i);
                var button = card?.GetComponent<Button>();
                var service = DragonBreederPlayerDataService.Instance;
                if (button != null) button.interactable = service?.IsReady == true && !unlocking && !service.IsLoadoutCommitPending &&
                    (owned || data.Gold >= CharacterUnlockRules.GoldCost);
                if (i < unlockGoldIcons.Length && unlockGoldIcons[i] != null)
                    unlockGoldIcons[i].gameObject.SetActive(!owned && button != null && button.interactable);
                Image stateButton = FindIn(card?.transform, "StateButton")?.GetComponent<Image>();
                if (stateButton != null) AuthoredGraphicStates.Apply(stateButton, i == selectedClass ? "Current" : owned ? "Owned" : null);
            }
            DragonBreederCharacter active = null;
            foreach (DragonBreederCharacter character in data?.Characters?.entries ?? Array.Empty<DragonBreederCharacter>())
                if (character != null && character.classId == classes[selectedClass]) active = character;
            SetUpgrade("Attack", active?.attackMasteryLevel);
            SetUpgrade("Hp", active?.hpMasteryLevel);
            RefreshBaseStats();
            DragonBreederLoadoutEntry loadout = data?.ActiveLoadout();
            for (int i = 0; i < 8; i++)
            {
                Image icon = Find("EquipmentIcon_" + i)?.GetComponent<Image>();
                Image frameImage = Find("EquipmentFrame_" + i)?.GetComponent<Image>();
                string id = loadout?.equipmentIds != null && i < loadout.equipmentIds.Length
                    ? loadout.equipmentIds[i] : null;
                DragonBreederEquipment equipment = data?.FindEquipment(id);
                if (equipment != null && !string.Equals(
                    CharacterUiIconCatalog.CanonicalEquipmentSlot(equipment.equipmentSlot), slots[i],
                    StringComparison.OrdinalIgnoreCase)) equipment = null;
                Sprite sprite = icons != null && equipment != null
                    ? icons.EquipmentFor(equipment.itemType, equipment.grade) : null;
                if (icon != null) { icon.sprite = sprite; icon.enabled = sprite != null; }
                if (frameImage != null) GradeSlotAppearance.BindFrame(frameImage, equipment == null ? emptySlotFrame : GradeFrame(equipment.grade));
                GradeEffectController.Apply(frameImage, equipment?.grade, equipment != null, Find("Equipment_" + i)?.transform);
                SetText("EquipmentLevel_" + i, equipment == null ? "" : "+" + equipment.enhancementLevel);
            }
            for (int i = 0; i < 3; i++)
            {
                string id = loadout?.dragonIds != null && i < loadout.dragonIds.Length ? loadout.dragonIds[i] : null;
                DragonBreederDragon dragon = data?.FindDragon(id);
                Image slotFrame = Find("Dragon_" + i)?.GetComponent<Image>();
                if (slotFrame != null) GradeSlotAppearance.BindFrame(slotFrame, dragon == null ? emptySlotFrame : GradeFrame(dragon.grade));
                GradeEffectController.Apply(slotFrame, dragon?.grade, dragon != null);
                Image icon = Find("DragonIcon_" + i)?.GetComponent<Image>();
                int.TryParse(dragon?.level, out int dragonLevel);
                string stage = dragonLevel <= 30 ? "baby" : dragonLevel <= 70 ? "child" : "adult";
                Sprite sprite = icons != null && dragon != null ? icons.Dragon(dragon.speciesId + "_" + stage) : null;
                if (icon != null) { icon.sprite = sprite; icon.enabled = sprite != null; }
                SetText("DragonPlus_" + i, sprite == null ? "+" : "");
            }
            int equipped = 0;
            foreach (string id in loadout?.dragonIds ?? Array.Empty<string>()) if (data?.FindDragon(id) != null) equipped++;
            SetText("DragonTitle", "출전 드래곤 (" + equipped + "/3)");
        }

        private Sprite GradeFrame(string grade)
        {
            return emptySlotFrame;
        }

        private Button UpgradeButton(string kind) => FindIn(Find("Upgrade" + kind)?.transform, "UpgradeButton")?.GetComponent<Button>();

        private void TrainCharacter(bool attack)
        {
            var service = DragonBreederPlayerDataService.Instance;
            if (unlocking || panel?.activeInHierarchy != true || service == null) return;
            using (CurrencyFlow.Use(UpgradeButton(attack ? "Attack" : "Hp")?.transform))
                service.TrainCharacter(attack);
            Refresh();
        }

        private void SetUpgrade(string kind, string levelText)
        {
            int.TryParse(levelText, out int level);
            bool attack = kind == "Attack";
            bool quoted = CharacterTrainingRules.TryQuote(attack, levelText, out var quote);
            SetText(kind + "Level", "Lv. " + level + "  ▶  Lv. " + ((long)level + 1));
            SetText(kind + "Gain", quoted ? quote.current.ToString("N0") + "  ▶  " + quote.next.ToString("N0") : "—  ▶  —");
            SetText(kind + "Cost", quoted ? quote.cost.ToString("N0") : "—");
            var button = UpgradeButton(kind);
            if (button != null) button.interactable = !unlocking && panel.activeInHierarchy &&
                DragonBreederPlayerDataService.Instance?.CanTrainCharacter(attack, out _) == true;
        }

        private void RefreshBaseStats()
        {
            var data = DragonBreederPlayerDataService.Instance?.Data;
            var character = Array.Find(data?.Characters?.entries ?? Array.Empty<DragonBreederCharacter>(), c => c.classId == data?.Profile?.activeClassId);
            long? attack = CharacterTrainingRules.TryQuote(true, character?.attackMasteryLevel, out var attackQuote)
                ? attackQuote.current : CharacterTrainingRules.BaseValue(true);
            long? hp = CharacterTrainingRules.TryQuote(false, character?.hpMasteryLevel, out var hpQuote)
                ? hpQuote.current : CharacterTrainingRules.BaseValue(false);
            var equipped = new System.Collections.Generic.List<DragonBreederEquipment>();
            var ids = data?.ActiveLoadout()?.equipmentIds;
            for (int i = 0; ids != null && i < ids.Length && i < slots.Length; i++) {
                var item = data.FindEquipment(ids[i]);
                if (item != null && string.Equals(CharacterUiIconCatalog.CanonicalEquipmentSlot(item.equipmentSlot), slots[i], StringComparison.OrdinalIgnoreCase))
                    equipped.Add(item);
            }
            SetText("AttackValue", CharacterTrainingRules.EquippedValue(attack, true, equipped)?.ToString("N0") ?? "—");
            SetText("HpValue", CharacterTrainingRules.EquippedValue(hp, false, equipped)?.ToString("N0") ?? "—");
        }

        private void ShowPopup(string name, string title)
        {
            GameObject popup = Find(name);
            if (popup == null) return;
            TMP_Text heading = FindIn(popup.transform, "Title")?.GetComponent<TMP_Text>();
            if (heading != null) heading.text = title;
            popup.SetActive(true);
        }

        private void ShowEquipmentPopup(int index)
        {
            GameObject popup = Find("EquipmentPopup");
            EquipmentSelectionPopup selection = popup?.GetComponent<EquipmentSelectionPopup>();
            if (selection != null) selection.Open(index);
            else ShowPopup("EquipmentPopup", slots[index]);
        }

        public void RefreshView() => Refresh();

        private void ShowDragonPopup(int index)
        {
            GameObject popup = Find("DragonPopup");
            DragonSelectionPopup selection = popup?.GetComponent<DragonSelectionPopup>();
            if (selection != null) selection.Open(index);
            else ShowPopup("DragonPopup", "드래곤 선택");
        }

        private void SetText(string name, string value)
        {
            TMP_Text label = Find(name)?.GetComponent<TMP_Text>();
            if (label != null) label.text = value;
        }

        private GameObject Find(string name) => FindIn(panel?.transform, name);
        private GameObject FindOutside(string name) => FindIn(transform, name);
        private static GameObject FindIn(Transform root, string name)
        {
            if (root == null) return null;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
            return null;
        }
    }
}
