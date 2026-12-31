using System;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ForgeScreenController : MonoBehaviour
    {
        public GameObject screen;
        public GameObject lobbyContent;
        public GameObject characterScreen;
        public GameObject normalBackground;
        public GameObject forgeBackground;
        public EquipmentSelectionPopup equipmentPopupSource;
        public CharacterUiIconCatalog icons;
        public Sprite[] gradeFrames;
        public Sprite emptySlotFrame;
        public Sprite tabSprite;
        public Sprite selectedTabSprite;
        public Sprite blacksmithStandard;
        public Sprite blacksmithSuccess;
        public Sprite blacksmithFail;
        private readonly NpcOutcomePortrait portrait = new NpcOutcomePortrait();
        public Sprite[] processingFrames;
        public float processingFramesPerSecond = 18;
        public TMP_Text[] enhancementOptionLabels;

        private static readonly string[] Tabs = { "tab_enhance", "tab_enchant", "tab_upgrade", "tab_sell" };
        private static readonly string[] Panels = { "Panel_Enhance", "Panel_Enchant", "Panel_Upgrade", "Panel_Sell" };
        private static readonly string[] Titles = { "장비 강화", "아이템 인챈트", "아이템 업그레이드", "아이템 판매" };
        private static readonly int[] BaseChances = { 100, 75, 50, 25, 1 };
        private static readonly int[] LevelCaps = { 10, 20, 30, 50, -1 };
        private static readonly int[] OptionCaps = { 20, 40, 60, 100, -1 };

        private EquipmentSelectionPopup forgePopup;
        private DragonBreederEquipment selected;
        private DragonBreederPlayerDataService subscribedService;
        private bool pending;
        private readonly System.Collections.Generic.Dictionary<UnityEngine.Object, string[]> equipmentOperations =
            new System.Collections.Generic.Dictionary<UnityEngine.Object, string[]>();
        private int currentTab;
        private int viewRevision;

        private Transform Find(string name)
        {
            if (screen == null) return null;
            // Shared UI lives directly under ForgeScreen. Repeated child names
            // inside other action panels must never resolve as enhancement UI.
            Transform shared = screen.transform.Find(name);
            if (shared != null) return shared;
            Transform enhancement = screen.transform.Find("Panel_Enhance");
            if (enhancement != null)
                foreach (Transform child in enhancement.GetComponentsInChildren<Transform>(true))
                    if (child.name == name) return child;
            return null;
        }

        private void Awake()
        {
            foreach (string name in new[] { "ForgeNextLevel", "ForgeResult" })
            {
                var label = Find(name)?.GetComponent<TMP_Text>();
                if (label != null) label.enabled = false;
            }
            WireNavigation("Btn_Forge", Open);
            Button close = Find("Close")?.GetComponent<Button>();
            if (close != null) close.onClick.AddListener(Close);
            WireNavigation("Btn_Character", Close);
            foreach (string name in new[] { "Btn_Nest", "Btn_Quest", "Btn_Research", "Btn_Bestiary" })
                WireNavigation(name, Close);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int tab = i;
                Button button = Find(Tabs[i])?.GetComponent<Button>();
                if (button != null) button.onClick.AddListener(() => SelectTab(tab));
            }
            Button slot = Find("ForgeEquipmentSlot")?.GetComponent<Button>();
            if (slot != null) slot.onClick.AddListener(ShowEquipmentSelection);
            Button manual = Find("Btn_enhance")?.GetComponent<Button>();
            if (manual != null) manual.onClick.AddListener(() => RequestEnhancement(1));
            if (screen != null) screen.SetActive(false);
            SetBackground(false);
        }

        private void OnEnable()
        {
            subscribedService = DragonBreederPlayerDataService.Instance;
            if (subscribedService != null) subscribedService.DataChanged += Refresh;
        }

        private void OnDisable()
        {
            portrait.Clear(this);
            selected = null;
            if (subscribedService != null) subscribedService.DataChanged -= Refresh;
            subscribedService = null;
        }

        private void WireNavigation(string name, UnityEngine.Events.UnityAction action)
        {
            Transform navigation = transform.Find("BottomNavigation/HitboxContainer/" + name);
            Button button = navigation?.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(action);
        }

        public void Open()
        {
            LobbyPanelMessage.Reset(screen);
            if (screen == null) return;
            if (characterScreen != null && characterScreen.activeSelf)
                GetComponent<CharacterScreenController>()?.Close();
            screen.SetActive(true);
            if (lobbyContent != null) lobbyContent.SetActive(false);
            SetBackground(true);
            SelectTab(0);
        }

        public void Close()
        {
            if (screen != null && screen.activeSelf)
                DragonBreeder.Backend.DragonBreederPlayerDataService.Instance?.FlushLocalChanges(menu: MenuUiKey.Forge);
            ClearEnhancementSelection();
            if (screen == null) return;
            foreach (var panel in screen.GetComponentsInChildren<ForgeEnchantPanel>(true)) panel.ClearRegisteredSelections();
            foreach (var panel in screen.GetComponentsInChildren<ForgeUpgradePanel>(true)) panel.ClearRegisteredSelections();
            foreach (var panel in screen.GetComponentsInChildren<ForgeSellPanel>(true)) panel.ClearRegisteredSelections();
            if (!screen.activeSelf) return;
            if (forgePopup != null) forgePopup.gameObject.SetActive(false);
            screen.SetActive(false);
            SetBackground(false);
            if (lobbyContent != null && (characterScreen == null || !characterScreen.activeSelf))
                lobbyContent.SetActive(true);
        }

        private void SetBackground(bool forge)
        {
            if (forgeBackground != null) forgeBackground.SetActive(forge);
            if (normalBackground != null) normalBackground.SetActive(!forge);
        }

        public void SelectTab(int index)
        {
            if (index != currentTab) {
                selected = null;
                foreach (var panel in screen.GetComponentsInChildren<ForgeEnchantPanel>(true)) panel.ClearRegisteredSelections();
                foreach (var panel in screen.GetComponentsInChildren<ForgeUpgradePanel>(true)) panel.ClearRegisteredSelections();
                foreach (var panel in screen.GetComponentsInChildren<ForgeSellPanel>(true)) panel.ClearRegisteredSelections();
            }
            currentTab = index;
            for (int i = 0; i < Panels.Length; i++)
            {
                Transform panel = screen.transform.Find(Panels[i]);
                if (panel != null) panel.gameObject.SetActive(index == i);
            }
            if (index != 0 && forgePopup != null) forgePopup.gameObject.SetActive(false);
            for (int i = 0; i < Tabs.Length; i++)
            {
                Image image = Find(Tabs[i])?.GetComponent<Image>();
                if (image != null) AuthoredGraphicStates.Apply(image, i == index ? "Selected" : null);
            }
            screen.GetComponent<MenuTabPresentation>()?.Select(index);
            Refresh();
        }

        private void ShowEquipmentSelection()
        {
            if (equipmentPopupSource == null || pending) return;
            if (forgePopup == null)
            {
                forgePopup = MenuUiRegistry.For(this)?.equipment;
                if (forgePopup == null) forgePopup = Instantiate(equipmentPopupSource, transform);
                forgePopup.name = "ForgeEquipmentPopup";
                Button close = forgePopup.transform.Find("Close")?.GetComponent<Button>();
                if (close != null) close.onClick.AddListener(() => forgePopup.gameObject.SetActive(false));
            }
            forgePopup.OpenForForge(item =>
            {
                var current = DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(item?.instanceId);
                if (current == null || current.locked || IsEquipmentBusy(current.instanceId, this)) return;
                selected = current;
                SetText("ForgeResult", "");
                Refresh();
            }, item => item != null && !item.locked && !IsEquipmentBusy(item.instanceId, this), "장비 선택",
                "아이템을 선택하세요", false, ClearEnhancementSelection, selected?.instanceId);
        }

        private void ClearEnhancementSelection()
        {
            selected = null;
            SetText("ForgeResult", "");
            Refresh();
        }

        public bool IsEquipmentBusy(string instanceId, UnityEngine.Object exceptOwner = null)
            => IsEquipmentBusy(instanceId, exceptOwner, false);

        // Caller has already resolved this item from the current owned inventory.
        internal bool IsOwnedEquipmentBusy(string instanceId, UnityEngine.Object exceptOwner)
            => IsEquipmentBusy(instanceId, exceptOwner, true);

        private bool IsEquipmentBusy(string instanceId, UnityEngine.Object exceptOwner, bool knownOwned)
        {
            if (string.IsNullOrEmpty(instanceId)) return false;
            foreach (var entry in equipmentOperations)
                if (entry.Key != null && entry.Key != exceptOwner && Array.IndexOf(entry.Value, instanceId) >= 0) return true;
            if (!knownOwned && DragonBreederPlayerDataService.Instance?.Data?.FindEquipment(instanceId) == null) return false;
            if (exceptOwner != this && selected?.instanceId == instanceId) return true;
            foreach (var panel in screen.GetComponentsInChildren<ForgeEnchantPanel>(true))
                if (panel != exceptOwner && panel.HasRegisteredEquipment(instanceId)) return true;
            foreach (var panel in screen.GetComponentsInChildren<ForgeUpgradePanel>(true))
                if (panel != exceptOwner && panel.HasRegisteredEquipment(instanceId)) return true;
            foreach (var panel in screen.GetComponentsInChildren<ForgeSellPanel>(true))
                if (panel != exceptOwner && panel.HasRegisteredEquipment(instanceId)) return true;
            return false;
        }

        public bool TryBeginEquipmentOperation(UnityEngine.Object owner, params string[] instanceIds)
        {
            if (owner == null || equipmentOperations.ContainsKey(owner)) return false;
            var unique = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (string id in instanceIds)
                if (string.IsNullOrEmpty(id) || !unique.Add(id) || IsEquipmentBusy(id, owner)) return false;
            equipmentOperations.Add(owner, (string[])instanceIds.Clone());
            return true;
        }

        public void EndEquipmentOperation(UnityEngine.Object owner)
        {
            equipmentOperations.Remove(owner);
            foreach (var popup in GetComponentsInChildren<EquipmentSelectionPopup>())
                popup.RefreshAvailability();
        }

        private long? Cost(string grade, int level)
        {
            if (level < 0 || !EquipmentEnhancementPrices.TryGet(grade, out int basis, out int increase)) return null;
            long amount = basis + (long)level * increase;
            return amount <= int.MaxValue ? amount : (long?)null;
        }

        private static int Rank(string grade) => grade?.ToUpperInvariant() switch
        {
            "D" => 0, "C" => 1, "B" => 2, "A" => 3, "S" => 4, _ => -1
        };

        private static bool Finished(DragonBreederEquipment equipment, int rank, int level)
        {
            if (rank < 0) return true;
            if (LevelCaps[rank] >= 0 && level >= LevelCaps[rank]) return true;
            if (OptionCaps[rank] < 0) return false;
            int numeric = 0;
            foreach (DragonBreederEquipmentOption option in equipment.options ?? Array.Empty<DragonBreederEquipmentOption>())
            {
                if (option == null || !int.TryParse(option.value, out int value)) continue;
                numeric++;
                if (value < OptionCaps[rank]) return false;
            }
            return numeric > 0;
        }

        private bool CanEnhance()
        {
            var service = DragonBreederPlayerDataService.Instance;
            var data = service?.Data;
            var item = data?.FindEquipment(selected?.instanceId);
            if (pending || currentTab != 0 || screen == null || !screen.activeInHierarchy || service == null ||
                !service.IsReady || service.IsLoadoutCommitPending || data.HasLoadoutDraft || item == null || item.locked ||
                IsEquipmentBusy(item.instanceId, this)) return false;
            int.TryParse(item.enhancementLevel, out int level);
            if (Finished(item, Rank(item.grade), level)) return false;
            long? cost = Cost(item.grade, level);
            return cost.HasValue && data.Gold >= cost.Value && Array.Exists(data.Resources?.minerals ??
                Array.Empty<DragonBreederResourceStack>(), stack => stack != null && stack.grade == item.grade && stack.quantity > 0);
        }

        // Reserve an affordable count using the rising-cost/all-success path.
        // The server still recalculates every actual attempt and stops at its cap.
        public int CalculateAutomaticEnhancementAttempts()
        {
            var data = DragonBreederPlayerDataService.Instance?.Data;
            var item = data?.FindEquipment(selected?.instanceId);
            if (item == null || !int.TryParse(item.enhancementLevel, out int level)) return 0;
            int rank = Rank(item.grade);
            if (rank < 0) return 0;
            long stock = 0;
            foreach (var stack in data.Resources?.minerals ?? Array.Empty<DragonBreederResourceStack>())
                if (stack != null && stack.grade == item.grade && stack.quantity > 0) stock += stack.quantity;
            long gold = data.Gold;
            var simulated = JsonUtility.FromJson<DragonBreederEquipment>(JsonUtility.ToJson(item));
            int count = 0;
            while (count < 500 && count < stock && !Finished(simulated, rank, level))
            {
                long? cost = Cost(item.grade, level);
                if (!cost.HasValue || cost.Value < 0 || gold < cost.Value || level == int.MaxValue) break;
                gold -= cost.Value;
                count++; level++;
                foreach (var option in simulated.options ?? Array.Empty<DragonBreederEquipmentOption>())
                    if (option != null && int.TryParse(option.value, out int value))
                        option.value = (OptionCaps[rank] < 0 ? Math.Min(int.MaxValue, (long)value + rank + 1) :
                            Math.Min(OptionCaps[rank], (long)value + rank + 1)).ToString();
            }
            return count;
        }

        private void RequestEnhancement(int attempts)
        {
            if (!CanEnhance()) return;
            if (attempts == 1)
            {
                // The action button is the execution trigger. Keep all inventory,
                // cost and pending-operation validation in Enhance itself.
                var activeDialog = OperationDialog.GetOrCreate(this);
                if (activeDialog != null && activeDialog.IsBusy) return;
                Enhance(1, false, result => OperationDialog.ShowResult(this, result));
                return;
            }
            bool automatic = attempts != 1;
            if (automatic) attempts = CalculateAutomaticEnhancementAttempts();
            if (attempts < 1) return;
            int quotedRevision = viewRevision;
            string id = selected.instanceId, grade = selected.grade, levelText = selected.enhancementLevel;
            int.TryParse(levelText, out int level);
            long cost = Cost(grade, level).Value;
            int chance = EnhancementChance(grade);
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog == null) return;
            dialog.TryShowConfirmation(this, new OperationDialogRequest
            {
                title = !automatic ? "장비 강화 확인" : "연속 강화 확인",
                details = equipmentPopupSource.DisplayName(selected) + "  +" + levelText +
                    (automatic ? "\n첫 시도 성공 확률 " : "\n성공 확률 ") + chance + "%" +
                    (automatic ? "\n회차별 성공 확률과 비용은 강화 단계·실패 보정에 따라 달라집니다." : ""),
                consumption = (!automatic ? "필요 골드 " : "첫 시도 필요 골드 ") + cost.ToString("N0") +
                    "\n" + grade + "급 광물 1개 / 시도" + (automatic ? "\n비용 상승·상한 기준 요청 " + attempts + "회 (한 번에 최대 500회). 서버가 매회 비용과 상한을 확인합니다." : ""),
                risk = "실패해도 주 장비는 유지되지만, 시도에 사용한 골드와 광물은 소모됩니다.",
                confirmLabel = !automatic ? "강화" : "연속 강화",
                processingFrames = processingFrames, processingFramesPerSecond = processingFramesPerSecond, processingTitle = "강화 중",
                canConfirm = () => CanEnhance() && (!automatic || quotedRevision == viewRevision) && selected.instanceId == id && selected.grade == grade &&
                    DragonBreederPlayerDataService.Instance.Data.FindEquipment(id)?.enhancementLevel == levelText &&
                    DragonBreederPlayerDataService.Instance.Data.FindEquipment(id)?.grade == grade && Cost(grade, level) == cost && EnhancementChance(grade) == chance,
                execute = done => Enhance(attempts, automatic, done)
            });
        }

        private static int EnhancementChance(string grade)
        {
            int rank = Rank(grade);
            if (rank < 0) return 0;
            int failures = 0;
            foreach (var pity in DragonBreederPlayerDataService.Instance?.Data?.Progress?.pity ?? Array.Empty<DragonBreederPity>())
                if (pity != null && pity.system == "enhance" && string.Equals(pity.grade, grade, StringComparison.OrdinalIgnoreCase)) failures = pity.failures;
            return Mathf.Min(100, BaseChances[rank] + failures);
        }

        private void Enhance(int attempts, bool automatic, Action<OperationDialogResult> finished)
        {
            if (!CanEnhance()) { finished(OperationDialogResult.Unavailable("강화할 대상 또는 보유 정보가 변경되었습니다.")); return; }
            if (automatic && CalculateAutomaticEnhancementAttempts() != attempts)
            { finished(OperationDialogResult.Unavailable("연속 강화 가능 횟수가 변경되었습니다. 다시 확인해 주세요.")); return; }
            DragonBreederPlayerDataService service = DragonBreederPlayerDataService.Instance;
            DragonBreederPlayerData data = service?.Data;
            selected = data?.FindEquipment(selected.instanceId);
            string pageKey = data?.FindEquipmentPageKey(selected.instanceId);
            if (string.IsNullOrEmpty(pageKey)) { finished(OperationDialogResult.Unavailable("장비 정보를 확인할 수 없습니다.")); return; }
            string instanceId = selected.instanceId;
            if (!TryBeginEquipmentOperation(this, instanceId)) { finished(OperationDialogResult.Unavailable("다른 작업에서 사용 중인 장비입니다.")); return; }
            pending = true;
            Refresh();
            Action<DragonBreederCommandResult> complete = result =>
            {
                if (this == null || !pending) return;
                pending = false;
                EndEquipmentOperation(this);
                if (result != null && result.ok)
                {
                    if (selected?.instanceId == instanceId) selected = service.Data?.FindEquipment(instanceId);
                    SetText("ForgeResult", result.attempted > 0 ? "" : "진행된 강화가 없습니다.");
                }
                else SetText("ForgeResult", "강화 불가: " + (result?.code ?? "UNKNOWN"));
                Refresh();
                bool hasOutcome = result != null && result.ok && result.attempted > 0 &&
                    result.succeeded >= 0 && result.succeeded <= result.attempted;
                bool success = hasOutcome && result.succeeded > 0;
                var resultItem = hasOutcome ? service.Data.FindEquipment(instanceId) : null;
                bool? lastSucceeded = !hasOutcome ? null : automatic ? (result.attemptResults?.Length == result.attempted ? result.attemptResults[result.attempted - 1]?.succeeded : (bool?)null) : success;
                if (lastSucceeded.HasValue)
                {
                    ShowOperationResult(lastSucceeded.Value);
                    ForgeResultFeedback.PlayFor(this, lastSucceeded.Value);
                }
                finished(new OperationDialogResult
                {
                    success = success,
                    messageText = automatic && hasOutcome
                        ? success ? "두드린 보람이 있네요. 장비가 한층 단단해졌어요!" : "아쉽네요. 이번엔 장비가 달라지지 않았어요."
                        : lastSucceeded.HasValue ? EquipmentDialogue("강화", lastSucceeded.Value) : null,
                    keepResultDialog = automatic && hasOutcome,
                    title = automatic && hasOutcome ? "연속 강화 결과" : hasOutcome ? success ? "성공" : "실패" : "강화 결과 확인",
                    item = automatic ? null : ResultItem(resultItem),
                    details = result != null && result.ok
                        ? hasOutcome ? automatic ? BatchResultPresentation.Format(result.attemptResults, result.attempted, result.stoppedBy) : "" :
                            result.attempted > 0 ? "강화 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요." : "진행된 강화가 없습니다."
                        : result?.message ?? result?.code ?? "결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."
                });
            };
            try
            {
                using (CurrencyFlow.Use(Find("Btn_enhance")?.GetComponent<RectTransform>()))
                {
                if (attempts == 1) service.EnhanceEquipmentSingle(pageKey, instanceId, complete);
                else service.EnhanceEquipmentChunk(pageKey, instanceId, attempts, complete);
                }
            }
            catch (Exception error)
            {
                pending = false;
                EndEquipmentOperation(this);
                Debug.LogException(error, this);
                Refresh();
                finished(OperationDialogResult.Unavailable("강화 결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."));
            }
        }

        public void ShowOperationResult(bool succeeded)
        {
            var image = Find("Blacksmith")?.GetComponent<Image>();
            portrait.Show(this, image, blacksmithStandard, succeeded ? blacksmithSuccess : blacksmithFail);
        }

        internal static string EquipmentDialogue(string action, bool succeeded) => (action, succeeded) switch
        {
            ("인챈트", true) => "좋아요! 장비에 새 힘이 깃들었어요.",
            ("인챈트", false) => "아쉽네요. 이번엔 새 힘이 장비에 스며들지 않았어요.",
            ("업그레이드", true) => "잘 나왔네요! 이제 제법 든든한 장비가 됐어요.",
            ("업그레이드", false) => "이런, 기대했던 만큼 달라지진 않았어요.",
            (_, true) => "됐어요! 전보다 훨씬 단단해졌네요.",
            _ => "아쉽네요. 이번엔 장비가 더 단단해지지 않았어요."
        };

        public OperationDialogItem ResultItem(DragonBreederEquipment equipment) => equipment == null ? null : new OperationDialogItem {
            icon = icons != null ? icons.EquipmentFor(equipment.itemType, equipment.grade) : null,
            frame = Frame(equipment.grade), grade = equipment.grade };

        private void Refresh()
        {
            viewRevision++;
            if (screen == null || !screen.activeSelf || currentTab != 0) return;
            DragonBreederPlayerData data = DragonBreederPlayerDataService.Instance?.Data;
            if (selected != null) selected = data?.FindEquipment(selected.instanceId);
            if (selected != null && (selected.locked || IsEquipmentBusy(selected.instanceId, this))) selected = null;
            string grade = selected?.grade;
            Image equipmentFrame = Find("ForgeEquipmentSlot")?.GetComponent<Image>();
            Image mineralFrame = Find("ForgeMineralSlot")?.GetComponent<Image>();
            Sprite frame = Frame(grade);
            if (equipmentFrame != null) GradeSlotAppearance.BindFrame(equipmentFrame, frame);
            GradeEffectController.Apply(equipmentFrame, grade, selected != null);
            if (mineralFrame != null) GradeSlotAppearance.BindFrame(mineralFrame, frame);
            Image icon = Find("ForgeEquipmentIcon")?.GetComponent<Image>();
            Sprite itemIcon = selected != null && icons != null ? icons.EquipmentFor(selected.itemType, grade) : null;
            if (icon != null) { icon.sprite = itemIcon; icon.enabled = itemIcon != null; }
            var mineralIcon = Find("ForgeMineralIcon")?.GetComponent<Image>();
            var mineralGlyph = Find("ForgeMineralGlyph")?.GetComponent<TMP_Text>();
            Sprite mineralSprite = icons != null ? icons.MineralFor(selected != null ? grade : "D") : null;
            if (mineralIcon != null) { mineralIcon.sprite = mineralSprite; mineralIcon.enabled = mineralSprite != null; }
            if (mineralGlyph != null) mineralGlyph.enabled = mineralSprite == null;
            SetText("ForgeEquipmentLevel", selected == null ? "+" : "+" + selected.enhancementLevel);
            long quantity = 0;
            foreach (DragonBreederResourceStack stack in data?.Resources?.minerals ?? Array.Empty<DragonBreederResourceStack>())
                if (stack != null && stack.quantity > 0 && string.Equals(stack.grade, grade, StringComparison.OrdinalIgnoreCase)) quantity += stack.quantity;
            GradeEffectController.Apply(mineralFrame, grade, selected != null && quantity > 0);
            SetText("ForgeMineralLabel", selected == null ? "광물 자동 선택" : grade + "급 광물  " + quantity + "개");
            SetText("ForgeMaterialCount", selected == null ? "" : quantity + " / 1");
            SetText("ForgeItemName", selected == null ? "장비를 선택하세요" : equipmentPopupSource.DisplayName(selected));
            int.TryParse(selected?.enhancementLevel, out int level);
            int rank = Rank(grade);
            bool finished = selected != null && Finished(selected, rank, level);
            RenderEnhancementOptions(selected, rank, finished);
            SetText("ForgeNextLevel", selected == null ? "강화 단계     장비 선택 대기" : finished
                ? "강화 단계     +" + level + "  (최대)"
                : "강화 단계     +" + level + "  →  +" + (level + 1));
            int failures = 0;
            foreach (DragonBreederPity pity in data?.Progress?.pity ?? Array.Empty<DragonBreederPity>())
                if (pity != null && pity.system == "enhance" &&
                    string.Equals(pity.grade, grade, StringComparison.OrdinalIgnoreCase)) failures = pity.failures;
            SetText("ForgeChance", "성공 확률\n" + (selected == null ? "—" : finished ? "최대 강화" :
                rank < 0 ? "정보 없음" :
                Mathf.Min(100, BaseChances[rank] + failures) + "%"));
            long? cost = selected == null || finished ? null : Cost(grade, level);
            SetText("ForgeGoldCost", (cost.HasValue ? cost.Value.ToString("N0") : "—") + "\n강화");
            Button manual = Find("Btn_enhance")?.GetComponent<Button>();
            bool ready = CanEnhance();
            if (manual != null) manual.interactable = ready;
        }

        private void RenderEnhancementOptions(DragonBreederEquipment item, int rank, bool finished)
        {
            if (enhancementOptionLabels == null) return;
            var options = item?.options ?? Array.Empty<DragonBreederEquipmentOption>();
            for (int i = 0; i < enhancementOptionLabels.Length; i++)
            {
                var label = enhancementOptionLabels[i];
                if (label == null) continue;
                bool added = false;
                var option = i < options.Length ? options[i] : null;
                if (option == null) { AuthoredGraphicStates.Apply(label, null); label.text = "—"; continue; }
                string name = ForgeOptionText.Name(equipmentPopupSource, option.id, out string unit);
                string line = name + "  " + option.value + unit;
                if (!finished && rank >= 0 && int.TryParse(option.value, out int value))
                {
                    long next = (long)value + rank + 1;
                    if (OptionCaps[rank] >= 0) next = Math.Min(next, OptionCaps[rank]);
                    long increase = next - value;
                    if (increase > 0) { added = true; line += "  (+" + increase + unit + ")"; }
                }
                label.text = line;
                AuthoredGraphicStates.Apply(label, added ? "Added" : null);
            }
        }

        private Sprite Frame(string grade)
        {
            return emptySlotFrame;
        }

        private void SetText(string name, string value)
        {
            TMP_Text label = Find(name)?.GetComponent<TMP_Text>();
            if (label != null) label.text = value;
        }
    }
}
