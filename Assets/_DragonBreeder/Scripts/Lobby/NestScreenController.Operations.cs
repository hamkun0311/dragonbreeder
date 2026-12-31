using System;
using System.Linq;
using DragonBreeder.Backend;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed partial class NestScreenController
    {
        private readonly NestOperationPreview[] operationPreviews = new NestOperationPreview[5];
        private int operationVersion;
        private bool operationExecuting;
        private NestOperations Operations
        {
            get
            {
#if UNITY_EDITOR
                if (DragonBreeder.Testing.OfflineUiSession.Enabled)
                    return GetComponent<DragonBreeder.Testing.OfflineNestOperations>();
#endif
                return GetComponents<NestOperations>().FirstOrDefault(p => !(p is PlayFabNestOperations)) ??
                    gameObject.AddComponent<LocalNestOperations>();
            }
        }
        private static readonly int[] OperationTabs = { 0, 0, 1, 2, 3 };
        private static readonly string[] ActionLabels = { "성장", "", "교배", "부화", "융합" };

        private Button OperationButton(int action)
        {
            if (action == 3 && hatchSlots?.Length > selectedHatchSlot && hatchSlots[selectedHatchSlot]?.hatchButton != null)
                return hatchSlots[selectedHatchSlot].hatchButton;
            string path = action == 0 ? "Btn_Grow" : action == 1 ? "Btn_GrowAuto" : "Btn_Execute";
            return panels[OperationTabs[action]].transform.Find(path)?.GetComponent<Button>();
        }

        private void WireOperationButtons()
        {
            for (int i = 0; i < 5; i++)
            {
                var button = OperationButton(i);
                if (button == null) continue;
                if (i == 1) { button.gameObject.SetActive(false); continue; }
                if (i == 3 && hatchSlots?.FirstOrDefault()?.hatchButton != null) continue; // Each authored row is wired separately.
                int action = i;
                button.onClick.AddListener(() => {
                    if (action == 3 && SelectedHatchJob(Operations)?.remainingSeconds <= 0) ClaimNestJob(1);
                    else RequestOperation(action);
                });
            }
            WirePresentationButtons();
        }

        private void InvalidateOperationPreviews()
        {
            operationVersion++;
            Array.Clear(operationPreviews, 0, operationPreviews.Length);
        }

        private NestOperationRequest BuildOperationRequest(int action)
        {
            if (action < 0 || action >= 5 || action == 1) return null;
            if (action == 3)
            {
                if (SelectedHatchJob(Operations) != null || selectedHatchSlot >= (Operations?.UnlockedHatchSlots ?? 0)) return null;
                if (eggGrade < 0 || eggGrade >= Grades.Length) return null;
                string grade = Grades[eggGrade];
                long stock = (DragonBreederPlayerDataService.Instance?.Data?.Resources?.eggs ??
                    Array.Empty<DragonBreederResourceStack>()).Where(e => e != null && e.grade == grade).Sum(e => (long)e.quantity);
                return stock > 0 ? new NestOperationRequest { kind = NestOperationKind.Hatching, eggGrade = grade, eggQuantity = 1, hatchSlot = selectedHatchSlot } : null;
            }
            int[] slots = action == 0 ? new[] { 0 } : action == 2 ? new[] { 1, 2 } : new[] { 3, 4 };
            if (slots.Any(slot => !CanSelect(slot, Dragon(slot)))) return null;
            return new NestOperationRequest
            {
                kind = action == 0 ? NestOperationKind.Growth : action == 2 ? NestOperationKind.Breeding : NestOperationKind.Fusion,
                automatic = false, maxAttempts = 1,
                dragonIds = slots.Select(slot => selectedIds[slot]).ToArray()
            };
        }

        private void RefreshOperationPreviews()
        {
            RefreshOperationButtons();
            var provider = Operations;
            if (provider == null || operationExecuting || DragonBreederPlayerDataService.Instance?.IsReady != true) return;
            int version = operationVersion;
            for (int i = 0; i < 5; i++)
            {
                if (i == 1 || OperationTabs[i] != CurrentTab) continue;
                int action = i;
                var request = BuildOperationRequest(action);
                if (request == null) continue;
                try
                {
                    provider.Preview(request, quote =>
                    {
                        if (this == null || version != operationVersion || provider != Operations ||
                            BuildOperationRequest(action)?.Key != request.Key) return;
                        operationPreviews[action] = quote;
                        RefreshOperationButtons();
                    });
                }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }

        private static bool ValidChance(NestOperationPreview quote) => quote?.hasChance == true &&
            !double.IsNaN(quote.chancePercent) && !double.IsInfinity(quote.chancePercent) && quote.chancePercent >= 0 && quote.chancePercent <= 100;

        private bool CanExecuteOperation(int action)
        {
            if (action < 0 || action >= 5 || action == 1) return false;
            var service = DragonBreederPlayerDataService.Instance;
            var quote = operationPreviews[action];
            if (operationExecuting || Operations == null || screen == null || !screen.activeInHierarchy || CurrentTab != OperationTabs[action] ||
                service == null || !service.IsReady || service.IsLoadoutCommitPending || service.Data.HasLoadoutDraft ||
                quote?.canExecute != true || !quote.hasGoldCost || quote.goldCost < 0 || service.Data.Gold < quote.goldCost ||
                BuildOperationRequest(action) == null) return false;
            return action != 2 && action != 4 || ValidChance(quote);
        }

        private void RefreshOperationButtons()
        {
            for (int i = 0; i < 5; i++)
            {
                if (i == 1) continue;
                var button = OperationButton(i);
                if (button != null) button.interactable = CanExecuteOperation(i);
                int tab = OperationTabs[i];
                var quote = operationPreviews[i];
                if (i == 0 && Dragon(0) != null)
                {
                    var dragon = Dragon(0);
                    string next = quote?.canExecute == true && int.TryParse(dragon.level, out int level) ? "Lv. " + (level + 1) :
                        int.TryParse(dragon.level, out int capped) && capped >= NestGrowthRules.LevelCap(dragon.grade) ? "최대 성장" : "—";
                    Text(panels[0], "LevelComparison", "Lv. " + dragon.level + "  →  " + next);
                }
                if (operationCostLabels != null && tab < operationCostLabels.Length && operationCostLabels[tab] != null)
                {
                    if (tab == 2)
                    {
                        string grade = eggGrade >= 0 && eggGrade < Grades.Length ? Grades[eggGrade] : SelectedHatchJob(Operations)?.eggGrade;
                        operationCostLabels[tab].text = quote?.hasGoldCost == true && quote.goldCost >= 0 ? quote.goldCost.ToString("N0") :
                            NestHatchingRules.TryGet(grade, out int gold, out _) ? gold.ToString("N0") : "";
                    }
                    else operationCostLabels[tab].text = (quote?.hasGoldCost == true && quote.goldCost >= 0 ? quote.goldCost.ToString("N0") : "—") + "\n" + ActionLabels[i];
                }
                if (operationChanceLabels != null && tab < operationChanceLabels.Length && operationChanceLabels[tab] != null)
                    operationChanceLabels[tab].text = "성공 확률\n" + (ValidChance(quote) ? quote.chancePercent.ToString("0.##") + "%" : "—");
                var status = panels[tab].transform.Find("Status")?.GetComponent<TMPro.TMP_Text>();
                if (status != null) status.text = quote?.details ?? "";
                if (status != null && (tab == 1 || tab == 3) && BuildOperationRequest(i) != null && string.IsNullOrEmpty(quote?.details))
                    status.text = tab == 1 ? "부모 중 높은 수치 상속\n옵션 합집합에서 선택" : "같은 등급만 융합 가능\n옵션별 높은 수치 상속";
            }
        }

        private void RequestOperation(int action)
        {
            if (!CanExecuteOperation(action)) return;
            var dialog = OperationDialog.GetOrCreate(this);
            if (dialog != null && dialog.IsBusy) return;
            var request = BuildOperationRequest(action);
            var quote = operationPreviews[action];
            var provider = Operations;
            if (provider == null || request == null) return;
            int epoch = selectionEpoch;
            operationExecuting = true;
            RefreshOperationButtons();
            try
            {
                using (CurrencyFlow.Use(OperationButton(action)))
                provider.Execute(request, quote.quoteId, result =>
                {
                    if (this == null || !operationExecuting) return;
                    operationExecuting = false;
                    if (result?.ok == true)
                    {
                        if (action == 2) {
                            selectedIds[1] = selectedIds[2] = null;
                            if (result.hasOutcome && epoch == selectionEpoch && CurrentTab == 1 && screen.activeSelf) breedingChildId = result.dragonId;
                        }
                        if (action == 3) eggGrade = -1;
                        if (action == 4) selectedIds[4] = null;
                    }
                    Refresh();
                    if (!screen.activeSelf) Array.Clear(selectedIds, 0, selectedIds.Length);
                    if (result?.ok == true && result.jobStarted) return;
                    ShowNestResult(result, ActionLabels[action]);
                });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                operationExecuting = false; Refresh();
                OperationDialog.ShowResult(this, OperationDialogResult.Unavailable("결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."));
            }
        }

        private void ShowNestResult(NestOperationResult result, string action)
        {
            bool confirmed = result?.ok == true && result.hasOutcome;
            string message = null;
            if (confirmed)
            {
                message = (action, result.succeeded) switch
                {
                    ("교배", true) => "어머, 새 식구가 태어났어요! 가까이 와서 봐요.",
                    ("교배", false) => "이번엔 새 식구를 만나지 못했네요. 아쉽지만 괜찮아요.",
                    ("부화", true) => "쉿, 알이 깨졌어요! 아기 드래곤에게 인사해 줘요.",
                    ("부화", false) => "아쉽게도 이번엔 알이 깨어나지 않았어요.",
                    ("융합", true) => "해냈네요! 어떤 힘이 깨어났는지 같이 볼까요?",
                    ("융합", false) => "아쉽네요. 이번엔 두 드래곤의 힘이 어우러지지 않았어요.",
                    (_, true) => "봐요, 드래곤이 한결 씩씩해졌어요!",
                    _ => "오늘은 성장이 더디네요. 너무 마음 쓰지 말아요."
                };
                var image = screen.transform.Find("Breeder")?.GetComponent<Image>();
                portrait.Show(this, image, breederStandard, result.succeeded ? breederSuccess : breederFail);
                if (screen.activeInHierarchy) ForgeResultFeedback.PlayFor(this, screen.transform, result.succeeded);
            }
            OperationDialog.ShowResult(this, new OperationDialogResult {
                messageText = message, success = confirmed && result.succeeded,
                title = confirmed ? result.succeeded ? "성공" : "실패" : "결과 확인",
                details = result?.details ?? "결과를 확인할 수 없습니다. 보유 내역을 확인해 주세요."
            });
        }
    }
}
