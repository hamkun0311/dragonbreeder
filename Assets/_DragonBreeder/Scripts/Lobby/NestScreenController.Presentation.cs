using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed partial class NestScreenController
    {
        public TMP_Text[] growthSkillLabels, breedingSkillLabels, fusionSkillLabels;
        public TMP_Text[] operationCostLabels, operationChanceLabels;
        public Button[] skillPageButtons;
        public TMP_Text[] jobStatusLabels;
        public Button[] jobClaimButtons;
        private readonly int[] skillPages = new int[4];
        private float nextJobRefresh;

        private void WirePresentationButtons()
        {
            Wire(panels[2], "Btn_RubySkip", SkipHatching);
            WireHatchSlots();
            for (int i = 0; i < (skillPageButtons?.Length ?? 0); i++)
            {
                int tab = i;
                if (skillPageButtons[i] != null) skillPageButtons[i].onClick.AddListener(() => { skillPages[tab]++; RefreshSkillPreviews(); });
            }
            for (int i = 0; i < (jobClaimButtons?.Length ?? 0); i++)
            {
                int index = i;
                if (jobClaimButtons[i] != null) jobClaimButtons[i].onClick.AddListener(() => ClaimNestJob(index));
            }
        }
        private void RefreshSkillPreviews()
        {
            RenderSkillList(0, growthSkillLabels, Dragon(0), null);
            RenderSkillList(1, breedingSkillLabels, Dragon(1) ?? (Dragon(2) == null ? Backend.DragonBreederPlayerDataService.Instance?.Data?.FindDragon(breedingChildId) : null), Dragon(2));
            RenderSkillList(3, fusionSkillLabels, Dragon(3), Dragon(4));
        }
        private void RenderSkillList(int tab, TMP_Text[] labels, Backend.DragonBreederDragon main, Backend.DragonBreederDragon material)
        {
            if (labels == null || labels.Length == 0) return;
            var owned = DragonSkillText.Skills(main);
            var union = owned.Concat(DragonSkillText.Skills(material)).Distinct().ToArray();
            int pages = Math.Max(1, (union.Length + labels.Length - 1) / labels.Length);
            skillPages[tab] %= pages;
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] == null) continue;
                int index = skillPages[tab] * labels.Length + i;
                bool added = false, reduced = false;
                string text = "—";
                if (index < union.Length)
                {
                    string id = union[index];
                    text = DragonSkillText.Name(id);
                    if (tab == 0 && main != null)
                    {
                        text += "  " + DragonSkillText.Effect(main, id);
                        if (int.TryParse(main.level, out int level) && level < NestGrowthRules.LevelCap(main.grade))
                            { added = true; text += " (+" + NestGrowthRules.SkillPercentPerLevel(main.grade) + "%)"; }
                    }
                    else {
                        long current = owned.Contains(id) ? DragonSkillText.EffectivePercent(main, id) : 0;
                        if (material == null || main == null) text += " " + (owned.Contains(id) ? current : DragonSkillText.EffectivePercent(material, id)) + "%";
                        else {
                            long target = DragonSkillValues.InheritedPercent(id, main, material);
                            long delta = target - current;
                            text += " " + (current == 0 ? target : current) + "%";
                            if (delta > 0 && current > 0) { added = true; text += " (+" + delta + "%)"; }
                            else if (delta < 0) { reduced = true; text += " (" + delta + "%)"; }
                            int rank = Array.IndexOf(Grades, main.grade);
                            int cap = new[] {2,4,6,8,11}[Math.Min(4, Math.Max(0, rank + (tab == 1 ? 1 : 0)))];
                            if (union.Length > cap) text += " (후보)";
                            if (!owned.Contains(id)) added = true;
                        }
                    }
                }
                labels[i].text = text;
                AuthoredGraphicStates.Apply(labels[i], reduced ? "Reduced" : added ? "Added" : null);
            }
            if (skillPageButtons != null && tab < skillPageButtons.Length && skillPageButtons[tab] != null)
            {
                skillPageButtons[tab].gameObject.SetActive(pages > 1);
                var text = skillPageButtons[tab].GetComponentInChildren<TMP_Text>(true);
                if (text != null) text.text = "스킬 " + (skillPages[tab] + 1) + "/" + pages;
            }
        }
        private void Update()
        {
            if (screen == null || !screen.activeInHierarchy || Time.unscaledTime < nextJobRefresh) return;
            nextJobRefresh = Time.unscaledTime + .25f;
            RefreshNestJobs();
        }
        private void RefreshNestJobs()
        {
            var provider = Operations;
            selectedHatchSlot = Math.Max(0, Math.Min(selectedHatchSlot, (provider?.UnlockedHatchSlots ?? 1) - 1));
            for (int i = 0; i < 2; i++)
            {
                var kind = i == 0 ? NestOperationKind.Breeding : NestOperationKind.Hatching;
                var job = i == 1 ? SelectedHatchJob(provider) : provider?.Jobs(kind).FirstOrDefault();
                var action = OperationButton(i == 0 ? 2 : 3);
                if (action != null) {
                    action.gameObject.SetActive(i == 1 || job == null);
                    if (job != null) action.interactable = false;
                }
                if (i == 0)
                {
                    foreach (string slot in new[] { "PrimarySlot", "SecondarySlot" })
                    {
                        var button = panels[1].transform.Find(slot)?.GetComponent<Button>();
                        if (button != null) button.interactable = !operationExecuting && job == null;
                    }
                    if (breedingSkillLabels?.FirstOrDefault() != null)
                        breedingSkillLabels[0].transform.parent.parent.gameObject.SetActive(job == null);
                }
                else {
                    foreach (string grade in Grades) {
                        long stock = (Backend.DragonBreederPlayerDataService.Instance?.Data?.Resources?.eggs ?? Array.Empty<Backend.DragonBreederResourceStack>()).Where(e => e != null && e.grade == grade).Sum(e => (long)e.quantity);
                        HatchEggRoot.transform.Find("Egg_" + grade).GetComponent<Button>().interactable = !operationExecuting && job == null && stock > 0;
                    }
                    var clear = panels[2].transform.Find("Btn_ClearSelection")?.GetComponent<Button>();
                    if (clear != null) clear.interactable = !operationExecuting && job == null && eggGrade >= 0;
                    Text(panels[2], "EggSelection", job != null ? job.eggGrade + "등급 순정 알 · " + (selectedHatchSlot + 1) + "번 슬롯" : eggGrade < 0 ? "부화할 알을 선택하세요" : Grades[eggGrade] + "등급 순정 알");
                    var skip = HatchSkipButton;
                    long ruby = 0;
                    bool priced = provider != null && job != null && provider.TryHatchSkipCost(job.id, out ruby) && ruby > 0;
                    if (skip != null) {
                        var service = Backend.DragonBreederPlayerDataService.Instance;
                        skip.interactable = !operationExecuting && priced && service?.IsReady == true &&
                            !service.IsLoadoutCommitPending && !service.Data.HasLoadoutDraft && service.Data.Ruby >= ruby;
                        var label = skip.transform.Find("GoldValue")?.GetComponent<TMP_Text>();
                        if (label != null) label.text = priced ? ruby.ToString("N0") : "";
                    }
                    // The same authored hatch button starts an empty slot and claims a completed one.
                    if (action != null && hatchSlots?.FirstOrDefault()?.hatchButton == null) {
                        var service = Backend.DragonBreederPlayerDataService.Instance;
                        action.gameObject.SetActive(true);
                        action.interactable = job == null ? CanExecuteOperation(3) : !operationExecuting && job.remainingSeconds <= 0 &&
                            service?.IsReady == true && !service.IsLoadoutCommitPending && !service.Data.HasLoadoutDraft;
                        Text(action.gameObject, "Label", job == null ? "부화 시작" : job.remainingSeconds <= 0 ? "부화" : "부화 중");
                        var goldValue = action.transform.Find("GoldValue");
                        if (goldValue != null) goldValue.gameObject.SetActive(job == null);
                        var goldIcon = action.transform.Find("GoldIcon");
                        if (goldIcon != null) goldIcon.gameObject.SetActive(job == null);
                    }
                    var status = panels[2].transform.Find("Status")?.GetComponent<TMP_Text>();
                    if (job != null && status != null) status.text = job.remainingSeconds > 0 && !priced ? "시간 단축 비용을 준비하고 있습니다." : "";
                }
                if (jobStatusLabels != null && i < jobStatusLabels.Length && jobStatusLabels[i] != null)
                    jobStatusLabels[i].text = i == 1 || job == null ? "" : job.remainingSeconds <= 0 ? "완료 · 결과를 확인하세요" :
                        "진행 중  " + TimeSpan.FromSeconds(Math.Ceiling(job.remainingSeconds)).ToString(@"hh\:mm\:ss");
                if (jobClaimButtons != null && i < jobClaimButtons.Length && jobClaimButtons[i] != null)
                {
                    jobClaimButtons[i].gameObject.SetActive(i == 0 && job != null);
                    jobClaimButtons[i].interactable = !operationExecuting && job != null && job.remainingSeconds <= 0;
                }
            }
            RenderHatchSlots(provider);
        }
        private void SkipHatching()
        {
            var service = Backend.DragonBreederPlayerDataService.Instance;
            if (operationExecuting || CurrentTab != 2 || screen?.activeInHierarchy != true || service?.IsReady != true || service.IsLoadoutCommitPending || service.Data.HasLoadoutDraft) return;
            var provider = Operations;
            var job = SelectedHatchJob(provider);
            if (job == null || job.remainingSeconds <= 0 || !provider.TryHatchSkipCost(job.id, out long cost) || cost <= 0 || service.Data.Ruby < cost) return;
            var origin = CurrencyFlow.Capture(HatchSkipButton);
            hatchActionError = null;
            operationExecuting = true; RefreshOperationButtons(); RefreshNestJobs();
            bool completed = false;
            try {
                using (CurrencyFlow.Use(origin)) provider.SkipHatching(job.id, cost, result => {
                    if (this == null || completed) return;
                    completed = true; operationExecuting = false;
                    if (result?.ok != true) hatchActionError = result?.details ?? "부화 시간 단축 결과를 확인하지 못했습니다.";
                    Refresh();
                });
            } catch (Exception e) {
                Debug.LogException(e, this); operationExecuting = false;
                hatchActionError = "부화 시간 단축 결과를 확인하지 못했습니다."; Refresh();
            }
        }
        private void ClaimNestJob(int index)
        {
            if (operationExecuting || screen == null || !screen.activeInHierarchy || CurrentTab != index + 1) return;
            var provider = Operations;
            var job = index == 1 ? SelectedHatchJob(provider) : provider?.Jobs(NestOperationKind.Breeding).FirstOrDefault();
            if (job == null || job.remainingSeconds > 0) return;
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog != null && dialog.IsBusy) return;
            int epoch = selectionEpoch;
            operationExecuting = true; RefreshOperationButtons(); RefreshNestJobs();
            try {
                provider.Claim(job.id, result => {
                    if (this == null || !operationExecuting) return;
                    if (index == 0 && result?.ok == true && result.hasOutcome && epoch == selectionEpoch && CurrentTab == 1) breedingChildId = result.dragonId;
                    operationExecuting = false; Refresh();
                    ShowNestResult(result, index == 0 ? "교배" : "부화");
                    if (index == 1 && result?.ok == true && result.hasOutcome && screen.activeInHierarchy && CurrentTab == 2)
                        hatchResultView?.Show(Backend.DragonBreederPlayerDataService.Instance?.Data?.FindDragon(result.dragonId), hatchCatalog, icons);
                });
            } catch (Exception e) {
                Debug.LogException(e, this); operationExecuting = false; Refresh();
                OperationDialog.ShowResult(this, OperationDialogResult.Unavailable("작업 결과를 확인할 수 없습니다."));
            }
        }
    }
}
