using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    [DefaultExecutionOrder(100)]
    public sealed class ResearchScreenController : MonoBehaviour
    {
        public GameObject screen, researchBackground, navigationSelection;
        public ForgeScreenController forge;
        public CharacterScreenController character;
        public NestScreenController nest;
        public QuestScreenController quest;
        public ResearchCatalog catalog;
        public ResearchCardView cardPrefab;
        public RectTransform content;
        public ScrollRect scroll;
        public Sprite emptyFrame;
        public Sprite[] gradeFrames;
        public TMP_Text nameLabel, descriptionLabel, effectLabel, fragmentsLabel, goldLabel, statusLabel, countLabel, sortLabel;
        public Image selectedFrame, selectedIcon;
        public Button researchButton, sortButton;
        private readonly Dictionary<string, ResearchCardView> cards = new Dictionary<string, ResearchCardView>();
        private DragonBreederPlayerDataService service;
        private ResearchOperations provider;
        private string selectedId;
        private bool sortByLevel, executing;
        private ResearchOperations Operations => GetComponent<ResearchOperations>();
        private ResearchDefinition Selected => catalog?.entries?.FirstOrDefault(d => d.id == selectedId);

        private void Awake()
        {
            foreach (var card in content.GetComponentsInChildren<ResearchCardView>(true))
            {
                string id = card.name;
                if (catalog.entries.All(d => d.id != id) || cards.ContainsKey(id)) continue;
                cards.Add(id, card); card.button.onClick.AddListener(() => Select(id));
            }
            screen.SetActive(false);
            researchBackground.SetActive(false);
            navigationSelection.SetActive(false);
            researchButton.onClick.AddListener(RequestResearch);
            sortButton.onClick.AddListener(() => { sortByLevel = !sortByLevel; Refresh(); scroll.verticalNormalizedPosition = 1; });
            Wire(screen.transform.Find("Close")?.GetComponent<Button>(), Close);
        }

        private void Start()
        {
            Wire(Navigation("Research"), Open);
            foreach (string name in new[] { "Character", "Forge", "Nest", "Quest", "Bestiary" }) Wire(Navigation(name), Close);
            SubscribeProvider();
        }

        private Button Navigation(string name) => transform.Find("BottomNavigation/HitboxContainer/Btn_" + name)?.GetComponent<Button>();
        private static void Wire(Button button, UnityEngine.Events.UnityAction action) { if (button != null) button.onClick.AddListener(action); }
        private void OnEnable()
        {
            service = DragonBreederPlayerDataService.Instance;
            if (service != null) service.DataChanged += Refresh;
            SubscribeProvider();
        }
        private void OnDisable()
        {
            if (service != null) service.DataChanged -= Refresh;
            if (provider != null) provider.Changed -= Refresh;
            provider = null; service = null;
        }
        private void SubscribeProvider()
        {
            var next = Operations;
            if (ReferenceEquals(provider, next)) return;
            if (provider != null) provider.Changed -= Refresh;
            provider = next;
            if (provider != null) provider.Changed += Refresh;
        }
        public void Open()
        {
            LobbyPanelMessage.Reset(screen);
            quest?.Close(); nest?.Close(); forge.Close(); character.Close();
            forge.lobbyContent.SetActive(false);
            forge.normalBackground.SetActive(false);
            researchBackground.SetActive(true);
            screen.SetActive(true);
            navigationSelection.SetActive(true);
            SubscribeProvider(); Refresh();
        }
        public void Close()
        {
            if (!screen.activeSelf) return;
            DragonBreeder.Backend.DragonBreederPlayerDataService.Instance?.FlushLocalChanges(menu: MenuUiKey.Research);
            screen.SetActive(false); researchBackground.SetActive(false); navigationSelection.SetActive(false);
            bool other = forge.screen.activeSelf || (nest != null && nest.screen.activeSelf) || (quest != null && quest.screen.activeSelf);
            forge.normalBackground.SetActive(!other);
            forge.lobbyContent.SetActive(!other && !character.panel.activeSelf);
        }
        public void Select(string id)
        {
            if (selectedId == id || catalog.entries.All(d => d.id != id)) return;
            if (cards.TryGetValue(selectedId ?? "", out var previous)) previous.selected.SetActive(false);
            selectedId = id;
            if (cards.TryGetValue(id, out var current)) current.selected.SetActive(true);
            RefreshSelected(Selected, State(id));
        }
        private ResearchState State(string id) => provider != null ? provider.Snapshot?.FirstOrDefault(s => s != null && s.id == id) : null;
        private long Fragments(string id) => (service?.Data?.Resources?.scrollFragments ?? Array.Empty<DragonBreederResourceStack>())
            .Where(s => s != null && s.resourceId == id && s.quantity > 0).Sum(s => (long)s.quantity);
        private static int Rank(string grade) => grade switch { "S" => 4, "A" => 3, "B" => 2, "C" => 1, _ => 0 };
        private Sprite Frame(string grade) => emptyFrame;
        private bool CanResearch(ResearchDefinition d, ResearchState s) => !executing && d != null && s != null &&
            s.hasQuote && s.canResearch && !s.maxLevel && !string.IsNullOrEmpty(s.revision) && s.requiredFragments >= 0 && s.goldCost >= 0 &&
            service?.IsReady == true && !service.IsLoadoutCommitPending && !service.Data.HasLoadoutDraft &&
            Fragments(d.id) >= s.requiredFragments && service.Data.Gold >= s.goldCost;

        public void Refresh()
        {
            if (screen == null || !screen.activeSelf || catalog == null) return;
            SubscribeProvider();
            var entries = catalog.entries ?? Array.Empty<ResearchDefinition>();
            // Local providers build every entry on Snapshot access. Capture once for this refresh,
            // rather than rebuilding the entire snapshot during sorting and each card binding.
            var states = (provider?.Snapshot ?? Array.Empty<ResearchState>()).Where(s => s != null && s.id != null)
                .GroupBy(s => s.id).ToDictionary(group => group.Key, group => group.First());
            ResearchState SnapshotState(string id) => id != null && states.TryGetValue(id, out var state) ? state : null;
            if (Selected == null) selectedId = entries.OrderByDescending(d => Rank(d.grade)).ThenBy(d => d.id, StringComparer.Ordinal).FirstOrDefault()?.id;
            var ordered = sortByLevel ? entries.OrderByDescending(d => SnapshotState(d.id)?.level ?? -1).ThenByDescending(d => Rank(d.grade))
                : entries.OrderByDescending(d => Rank(d.grade)).ThenByDescending(d => SnapshotState(d.id)?.level ?? -1);
            int index = 0;
            foreach (var d in ordered.ThenBy(d => d.id, StringComparer.Ordinal))
            {
                if (!cards.TryGetValue(d.id, out var card))
                {
                    card = Instantiate(cardPrefab, content); card.name = d.id;
                    cards.Add(d.id, card); string id = d.id; card.button.onClick.AddListener(() => Select(id));
                }
                if (card.transform.GetSiblingIndex() != index) card.transform.SetSiblingIndex(index);
                index++;
                var state = SnapshotState(d.id);
                card.Render(d, state, Frame(d.grade), Fragments(d.id), d.id == selectedId, CanResearch(d, state));
            }
            countLabel.text = "스크롤 목록 (" + entries.Length + ")";
            sortLabel.text = sortByLevel ? "레벨순" : "등급순";
            RefreshSelected(Selected, SnapshotState(selectedId));
        }
        private void RefreshSelected(ResearchDefinition selected, ResearchState state)
        {
            nameLabel.text = selected == null ? "스크롤을 선택하세요" : selected.displayName + "  ·  " + selected.grade + "등급  " + (state == null ? "Lv.—" : state.maxLevel ? "MAX" : "Lv." + state.level);
            descriptionLabel.text = selected?.description ?? "";
            GradeSlotAppearance.BindFrame(selectedFrame, selected == null ? emptyFrame : Frame(selected.grade));
            GradeSlotAppearance.Apply(selectedFrame, selected?.grade, selected != null);
            selectedIcon.sprite = selected?.icon; selectedIcon.enabled = selectedIcon.sprite != null;
            effectLabel.text = state == null ? "현재 효과  —     →     다음 효과  —" : "현재  " + state.currentEffect + (state.maxLevel ? "  (MAX)" : "     →     다음  " + state.nextEffect);
            long owned = Fragments(selectedId);
            fragmentsLabel.text = owned.ToString("N0") + " / " + (state?.hasQuote == true ? state.requiredFragments.ToString("N0") : "—");
            goldLabel.text = state?.hasQuote == true ? state.goldCost.ToString("N0") : "—";
            AuthoredGraphicStates.Apply(fragmentsLabel, state?.hasQuote == true && owned < state.requiredFragments ? "Insufficient" : null);
            AuthoredGraphicStates.Apply(goldLabel, state?.hasQuote == true && (service?.Data?.Gold ?? 0) < state.goldCost ? "Insufficient" : null);
            researchButton.interactable = CanResearch(selected, state);
            if (statusLabel != null)
                statusLabel.text = executing ? "연구 진행 중…" : state?.maxLevel == true ? "최대 연구 단계입니다." : state?.notice ??
                    (provider == null || state?.hasQuote != true ? "연구 정보를 준비 중입니다." : owned < state.requiredFragments ? "스크롤 조각이 부족합니다." : (service?.Data?.Gold ?? 0) < state.goldCost ? "골드가 부족합니다." : "전투에서 해당 스크롤을 선택하면 연구 효과가 적용됩니다.");
        }
        private void RequestResearch()
        {
            var d = Selected; var s = State(selectedId);
            if (!CanResearch(d, s)) return;
            var operations = provider; string id = d.id, revision = s.revision;
            int level = s.level, fragments = s.requiredFragments; long gold = s.goldCost;
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog == null) return;
            dialog.TryShowConfirmation(this, new OperationDialogRequest
            {
                currencyOrigin = CurrencyFlow.Capture(researchButton),
                title = "스크롤 연구", details = d.displayName + "  Lv." + level + " → Lv." + (level + 1),
                consumption = "조각 " + fragments + "개 / 골드 " + gold.ToString("N0") + " G",
                risk = "전투에서 해당 스크롤을 선택하면 연구 효과가 적용됩니다.", confirmLabel = "연구하기",
                canConfirm = () => { var current = State(id); return screen.activeInHierarchy && selectedId == id && provider == operations &&
                    CanResearch(d, current) && current.revision == revision && current.level == level && current.requiredFragments == fragments && current.goldCost == gold; },
                execute = done =>
                {
                    executing = true; Refresh();
                    bool completed = false;
                    Action<ResearchResult> complete = result =>
                    {
                        if (completed) return; completed = true;
                        if (this != null) { executing = false; Refresh(); }
                        done(new OperationDialogResult { title = "연구 결과", success = result?.success == true,
                            messageText = result?.success == true ? "풀어냈어요! 이제 이 스크롤의 힘을 직접 써 볼 수 있겠네요." : null,
                            details = result?.message ?? "연구 결과를 확인할 수 없습니다." });
                    };
                    try { operations.Execute(id, revision, complete); }
                    catch (Exception error) { Debug.LogException(error, this); complete(new ResearchResult { message = "연구 결과를 확인할 수 없습니다. 보유 정보를 확인해 주세요." }); }
                }
            });
        }
    }
}
