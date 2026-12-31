using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DragonBreeder.Lobby
{
    public sealed partial class NestScreenController
    {
        public NestHatchSlotView[] hatchSlots;
        public GameObject hatchEggPicker, hatchEggChoices;
        public Button hatchEggClose;
        public TMP_Text hatchEggTitle;
        private string hatchActionError, lastHatchPrompt;
        private GameObject HatchEggRoot => hatchEggChoices != null ? hatchEggChoices : panels[2];
        private Button HatchSkipButton => hatchSlots?.Length > selectedHatchSlot && hatchSlots[selectedHatchSlot]?.skipButton != null
            ? hatchSlots[selectedHatchSlot].skipButton : panels[2].transform.Find("Btn_RubySkip")?.GetComponent<Button>();
        private void CloseHatchEggPicker() { if (hatchEggPicker != null) hatchEggPicker.SetActive(false); }
        private NestJobView SelectedHatchJob(NestOperations provider) => provider?.Jobs(NestOperationKind.Hatching).FirstOrDefault(j => j.slot == selectedHatchSlot);
        private void WireHatchSlots()
        {
            CloseHatchEggPicker();
            if (hatchEggClose != null) hatchEggClose.onClick.AddListener(CloseHatchEggPicker);
            for (int i = 0; i < (hatchSlots?.Length ?? 0); i++) {
                int slot = i;
                if (hatchSlots[i]?.button != null) hatchSlots[i].button.onClick.AddListener(() => SelectHatchSlot(slot));
                if (hatchSlots[i]?.hatchButton != null) hatchSlots[i].hatchButton.onClick.AddListener(() => {
                    if (operationExecuting || CurrentTab != 2 || !screen.activeInHierarchy) return;
                    hatchActionError = null;
                    if (slot >= (Operations?.UnlockedHatchSlots ?? 0)) { UnlockHatchSlotDirect(slot); return; }
                    if (selectedHatchSlot != slot) { eggGrade = -1; selectedHatchSlot = slot; Refresh(); }
                    if (SelectedHatchJob(Operations)?.remainingSeconds <= 0) ClaimNestJob(1);
                    else if (SelectedHatchJob(Operations) == null && eggGrade < 0) SelectHatchSlot(slot);
                    else RequestOperation(3);
                });
                if (hatchSlots[i]?.skipButton != null) hatchSlots[i].skipButton.onClick.AddListener(() => {
                    if (operationExecuting || CurrentTab != 2 || !screen.activeInHierarchy) return;
                    hatchActionError = null;
                    if (selectedHatchSlot != slot) { eggGrade = -1; selectedHatchSlot = slot; Refresh(); }
                    SkipHatching();
                });
            }
        }
        private void RenderHatchSlots(NestOperations provider)
        {
            var jobs = provider?.Jobs(NestOperationKind.Hatching) ?? Array.Empty<NestJobView>();
            for (int i = 0; i < (hatchSlots?.Length ?? 0); i++)
                if (hatchSlots[i] != null) {
                    var view = hatchSlots[i];
                    var job = jobs.FirstOrDefault(j => j.slot == i);
                    bool selected = i == selectedHatchSlot, unlocked = i < (provider?.UnlockedHatchSlots ?? 1);
                    view.Render(i, selected, unlocked, provider?.CanUnlockHatchSlot(i) == true, operationExecuting, job, icons);
                    if (selected && job == null && eggGrade >= 0) {
                        view.egg.sprite = icons?.EggFor(Grades[eggGrade]); view.egg.enabled = view.egg.sprite != null;
                        view.status.text = ""; view.heading.text = "▶ 선택 · " + (i + 1) + "번 슬롯\n" + Grades[eggGrade] + "등급 알 · 시작 대기";
                    }
                    var service = DragonBreederPlayerDataService.Instance;
                    bool ready = !operationExecuting && service?.IsReady == true && !service.IsLoadoutCommitPending && !service.Data.HasLoadoutDraft;
                    if (view.hatchButton != null) {
                        bool pending = job == null && selected && eggGrade >= 0;
                        view.hatchButton.gameObject.SetActive(true);
                        view.hatchButton.interactable = ready && (!unlocked ? provider?.CanUnlockHatchSlot(i) == true :
                            job != null ? job.remainingSeconds <= 0 : !pending || CanExecuteOperation(3));
                        view.hatchLabel.text = !unlocked ? QuestRules.UnlockCost(i).ToString("N0") + "\n해금" :
                            job != null ? job.remainingSeconds <= 0 ? "확인" : TimeSpan.FromSeconds(Math.Ceiling(job.remainingSeconds)).ToString(@"hh\:mm\:ss") :
                            pending ? "" : "부화";
                        view.hatchLabel.gameObject.SetActive(!pending);
                        view.hatchCost.gameObject.SetActive(pending);
                        var quote = operationPreviews[3];
                        view.hatchCost.text = pending ? quote?.hasGoldCost == true ? quote.goldCost.ToString("N0") :
                            NestHatchingRules.TryGet(Grades[eggGrade], out int cost, out _) ? cost.ToString("N0") : "" : "";
                        view.hatchGoldIcon.SetActive(pending);
                    }
                    if (view.skipButton != null) {
                        view.skipButton.gameObject.SetActive(unlocked);
                        long ruby = 0; bool priced = job != null && job.remainingSeconds > 0 && provider.TryHatchSkipCost(job.id, out ruby) && ruby > 0;
                        view.skipButton.interactable = ready && priced && service.Data.Ruby >= ruby;
                        view.skipCost.text = priced ? ruby.ToString("N0") : "";
                    }
                }
            if (CurrentTab == 2 && screen.activeInHierarchy)
            {
                var selected = jobs.FirstOrDefault(j => j.slot == selectedHatchSlot);
                var quote = operationPreviews[3];
                string notice = hatchActionError;
                if (notice == null && selected == null && eggGrade >= 0 && quote?.canExecute == false)
                    notice = quote.details;
                if (!string.IsNullOrWhiteSpace(notice)) Text(panels[2], "Status", notice);

                string prompt;
                if (hatchActionError != null) prompt = "앗, 알을 돌보던 중에 문제가 생겼어요. 아래 안내를 같이 봐요.";
                else if (selected != null) prompt = selected.remainingSeconds <= 0
                    ? "알이 흔들려요! 아기 드래곤을 만나러 가요."
                    : "알이 따뜻하게 쉬고 있어요. 조금만 더 기다려 줘요.";
                else if (eggGrade < 0) prompt = "어떤 알을 품어 줄까요? 빈 둥지를 골라 봐요.";
                else if (quote?.canExecute == false) prompt = "아직 부화할 준비가 덜 됐어요. 아래 안내를 봐요.";
                else prompt = "알을 골랐네요! 준비가 됐다면 부화를 시작해 봐요.";

                if (prompt != lastHatchPrompt)
                {
                    lastHatchPrompt = prompt;
                    LobbyPanelMessage.Set(screen, prompt);
                }
            }
        }
        private void SelectHatchSlot(int slot)
        {
            if (operationExecuting || CurrentTab != 2 || screen?.activeInHierarchy != true || slot < 0 || slot >= QuestRules.SlotCount) return;
            hatchActionError = null;
            lastHatchPrompt = null;
            var provider = Operations;
            if (provider == null) return;
            if (slot < provider.UnlockedHatchSlots) {
                if (selectedHatchSlot != slot) eggGrade = -1;
                selectedHatchSlot = slot; Refresh();
                if (SelectedHatchJob(provider) == null && hatchEggPicker != null) {
                    hatchEggTitle.text = (slot + 1) + "번 슬롯 · 부화할 알 선택";
                    hatchEggPicker.SetActive(true);
                }
                return;
            }
        }
        private void UnlockHatchSlotDirect(int slot)
        {
            var service = DragonBreederPlayerDataService.Instance;
            var provider = Operations;
            if (operationExecuting || CurrentTab != 2 || !screen.activeInHierarchy || service?.IsReady != true ||
                service.IsLoadoutCommitPending || service.Data.HasLoadoutDraft || provider?.CanUnlockHatchSlot(slot) != true) return;
            operationExecuting = true; RefreshOperationButtons(); RefreshNestJobs();
            bool completed = false;
            try {
                using (CurrencyFlow.Use(hatchSlots[slot].hatchButton)) provider.UnlockHatchSlot(slot, result => {
                    if (this == null || completed) return;
                    completed = true; operationExecuting = false;
                    if (result?.ok == true) { eggGrade = -1; selectedHatchSlot = slot; }
                    else hatchActionError = result?.details ?? "해금 결과를 확인할 수 없습니다.";
                    Refresh();
                });
            } catch (Exception e) {
                Debug.LogException(e, this); hatchActionError = "해금 결과를 확인할 수 없습니다."; operationExecuting = false; Refresh();
            }
        }
    }
}
