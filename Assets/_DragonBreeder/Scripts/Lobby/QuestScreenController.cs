using System;
using System.Linq;
using DragonBreeder.Backend;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class QuestScreenController : MonoBehaviour
    {
        public const string DispatchMessage = "어서 와요! 드래곤과 함께 다녀올 곳을 골라 봐요.";
        public GameObject screen, questBackground, detailPanel;
        public ForgeScreenController forge;
        public CharacterScreenController character;
        public NestScreenController nest;
        public DragonSelectionPopup popupSource;
        public CharacterUiIconCatalog icons;
        public Sprite emptyFrame;
        public Sprite[] gradeFrames;
        public QuestSlotView[] slots;
        public TMP_Text totalLabel, statusLabel, detailTitle, detailInfo, detailGold, detailStatus, assignLabel;
        public Image detailFrame, detailPortrait;
        public Button claimAllButton, adAllButton, assignButton, recallButton, detailClaimButton, detailAdButton;

        private DragonSelectionPopup picker;
        private DragonBreederPlayerDataService service;
        private QuestOperations subscribedProvider;
        private int detailIndex = -1, quoteVersion;
        private string candidateId;
        private bool previewing, executing;
        private QuestRequest pending;
        private QuestOperations Operations => GetComponent<QuestOperations>();
        private DragonBreederQuest Snapshot => Operations?.Snapshot ?? service?.Data?.Quest;
        private bool Ready => Operations != null && service?.IsReady == true &&
            !service.IsLoadoutCommitPending && !service.Data.HasLoadoutDraft;
        public bool IsExecuting => executing;

        private void Awake()
        {
            screen.SetActive(false);
            questBackground.SetActive(false);
            detailPanel.SetActive(false);
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                slots[i].selectButton.onClick.AddListener(() => OpenSlotPicker(index));
                slots[i].claimButton.onClick.AddListener(() => Request(QuestAction.Claim, index));
                slots[i].adButton.onClick.AddListener(() => Request(QuestAction.ClaimAd, index));
                slots[i].unlockButton.onClick.AddListener(() => Request(QuestAction.Unlock, index));
            }
            Wire(screen, "Close", Close);
            Wire(detailPanel, "Back", CloseDetail);
            Wire(detailPanel, "Choose", ShowPicker);
            assignButton.onClick.AddListener(() => Request(QuestAction.Assign, detailIndex, candidateId));
            recallButton.onClick.AddListener(() => Request(QuestAction.Recall, detailIndex));
            detailClaimButton.onClick.AddListener(() => Request(QuestAction.Claim, detailIndex));
            detailAdButton.onClick.AddListener(() => Request(QuestAction.ClaimAd, detailIndex));
        }

        private void Start()
        {
            Wire(gameObject, "BottomNavigation/HitboxContainer/Btn_Quest", Open);
            foreach (string name in new[] { "Character", "Forge", "Nest", "Research", "Bestiary" })
                Wire(gameObject, "BottomNavigation/HitboxContainer/Btn_" + name, Close);
            SubscribeProvider();
        }

        private void OnEnable()
        {
            service = DragonBreederPlayerDataService.Instance;
            if (service != null) service.DataChanged += Refresh;
            SubscribeProvider();
        }

        private void OnDisable()
        {
            if (service != null) service.DataChanged -= Refresh;
            if (subscribedProvider != null) subscribedProvider.Changed -= Refresh;
            subscribedProvider = null;
            service = null;
        }

        private void SubscribeProvider()
        {
            if (subscribedProvider == Operations) return;
            if (subscribedProvider != null) subscribedProvider.Changed -= Refresh;
            subscribedProvider = Operations;
            if (subscribedProvider != null) subscribedProvider.Changed += Refresh;
        }

        private static void Wire(GameObject root, string path, UnityEngine.Events.UnityAction action)
        {
            var button = root.transform.Find(path)?.GetComponent<Button>();
            if (button != null) button.onClick.AddListener(action);
        }

        public void Open()
        {
            LobbyPanelMessage.Reset(screen);
            nest?.Close(); forge.Close(); character.Close();
            forge.lobbyContent.SetActive(false);
            forge.normalBackground.SetActive(false);
            questBackground.SetActive(true);
            screen.SetActive(true);
            CloseDetail();
            SubscribeProvider();
            SetStatus("");
            Refresh();
        }

        public void Close()
        {
            if (!screen.activeSelf) return;
            DragonBreeder.Backend.DragonBreederPlayerDataService.Instance?.FlushLocalChanges(menu: MenuUiKey.Quest);
            quoteVersion++;
            previewing = false;
            candidateId = null;
            if (picker != null) picker.gameObject.SetActive(false);
            screen.SetActive(false);
            questBackground.SetActive(false);
            bool another = forge.screen.activeSelf || (nest != null && nest.screen.activeSelf);
            forge.normalBackground.SetActive(!another);
            if (!another && !character.panel.activeSelf) forge.lobbyContent.SetActive(true);
        }

        public DragonBreederQuestSlot Slot(int index)
        {
            var snapshot = Snapshot;
            var state = snapshot?.slots?.FirstOrDefault(s => s != null && s.index == index);
            if (state != null) return state;
            string legacy = index >= 0 && index < (snapshot?.dispatchSlots?.Length ?? 0) ? snapshot.dispatchSlots[index] : null;
            return new DragonBreederQuestSlot { index = index, unlocked = index == 0 || !string.IsNullOrEmpty(legacy),
                dragonId = legacy, unlockCost = QuestRules.UnlockCost(index) };
        }

        public bool IsDragonRegistered(string id, int exceptSlot = -1)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < QuestRules.SlotCount; i++)
                if (i != exceptSlot && Slot(i).dragonId == id) return true;
            return executing && pending?.action == QuestAction.Assign && pending.slot != exceptSlot && pending.dragonId == id;
        }

        public bool CanSelect(int index, DragonBreederDragon dragon)
        {
            dragon = service?.Data?.FindDragon(dragon?.instanceId);
            return dragon != null && Slot(index).unlocked && !DragonUsage.InLoadout(dragon.instanceId) &&
                !DragonUsage.InNest(dragon.instanceId) && !DragonUsage.InQuest(dragon.instanceId, index);
        }

        public bool CanUnlock(int index, long cost) => index > 0 && index < QuestRules.SlotCount &&
            !Slot(index).unlocked && Enumerable.Range(0, index).All(i => Slot(i).unlocked) &&
            cost >= 0 && (service?.Data?.Gold ?? 0) >= cost;

        public void OpenDetail(int index)
            => OpenSlotPicker(index); // Preserve older serialized navigation bindings.

        public void OpenSlotPicker(int index)
        {
            if (index < 0 || index >= slots.Length || !Slot(index).unlocked || !Ready || executing || previewing || !screen.activeInHierarchy) return;
            detailIndex = index; candidateId = null;
            detailPanel.SetActive(false); ShowPicker();
        }

        private void CloseDetail()
        {
            detailPanel.SetActive(false); detailIndex = -1; candidateId = null;
        }

        public void ShowPicker()
        {
            if (detailIndex < 0 || executing || previewing || service?.IsReady != true || popupSource == null) return;
            if (picker == null)
            {
                picker = MenuUiRegistry.For(this)?.dragon;
                if (picker == null) picker = Instantiate(popupSource, screen.transform);
                picker.name = "QuestDragonPopup";
                var close = picker.transform.Find("Close")?.GetComponent<Button>();
                if (close != null)
                {
                    close.onClick = new Button.ButtonClickedEvent();
                    close.onClick.AddListener(() => picker.gameObject.SetActive(false));
                }
            }
            int index = detailIndex;
            picker.OpenForSelection("드래곤 선택", Slot(index).dragonId, dragon =>
            {
                if (detailIndex != index || !screen.activeInHierarchy || !CanSelect(index, dragon)) return;
                candidateId = dragon.instanceId;
                Request(QuestAction.Assign, index, candidateId);
            }, dragon => CanSelect(index, dragon), () => Request(QuestAction.Recall, index));
        }

        public void Refresh()
        {
            if (screen == null || !screen.activeSelf) return;
            bool busy = executing || previewing;
            LobbyPanelMessage.Reset(screen);
            for (int i = 0; i < slots.Length; i++)
            {
                var state = Slot(i);
                slots[i].Render(i, state, service?.Data?.FindDragon(state.dragonId), this, Ready, busy, Operations?.CanClaimAd == true);
            }
            if (detailIndex >= 0 && detailPanel.activeSelf) RenderDetail(busy);
        }

        private void RenderDetail(bool busy)
        {
            var state = Slot(detailIndex);
            var current = service?.Data?.FindDragon(state.dragonId);
            var candidate = service?.Data?.FindDragon(candidateId);
            var dragon = candidate ?? current;
            detailTitle.text = "슬롯 " + (detailIndex + 1) + " · " + (current != null ? "파견 중" : "비어 있음");
            GradeSlotAppearance.BindFrame(detailFrame, Frame(dragon?.grade));
            GradeSlotAppearance.Apply(detailFrame, dragon?.grade, dragon != null);
            detailPortrait.sprite = Icon(dragon);
            detailPortrait.enabled = detailPortrait.sprite != null;
            long hourly = QuestRules.HourlyGold(dragon);
            detailInfo.text = dragon == null ? "드래곤을 선택해 주세요" : DragonName(dragon) + "\n" + dragon.grade + "등급  ·  Lv." + dragon.level +
                "\n시간당 " + hourly.ToString("N0") + " G  ·  새 12시간 기준 " + (hourly * 12).ToString("N0") + " G";
            double seconds = Math.Max(0, Math.Min(QuestRules.MaxSeconds, state.productionSeconds));
            detailGold.text = "누적 시간  " + TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss") + " / 12:00:00\n" +
                "누적 골드  " + Math.Max(0, state.accruedGold).ToString("N0") + " G\n광고 수령  " + QuestRules.AdGold(Math.Max(0, state.accruedGold)).ToString("N0") + " G";
            detailStatus.text = candidate != null && candidate.instanceId != state.dragonId ? "선택한 드래곤 · 파견 버튼을 눌러 등록하세요" :
                "드래곤을 회수하거나 교체해도 누적 골드와 시간은 유지됩니다.";
            assignLabel.text = current == null ? "선택한 드래곤 파견" : "선택한 드래곤으로 교체";
            assignButton.interactable = Ready && !busy && candidate != null && candidate.instanceId != state.dragonId && CanSelect(detailIndex, candidate);
            recallButton.interactable = Ready && !busy && !string.IsNullOrEmpty(state.dragonId);
            detailClaimButton.interactable = Ready && !busy && state.accruedGold > 0;
            detailAdButton.interactable = detailClaimButton.interactable && Operations.CanClaimAd;
            detailPanel.transform.Find("Choose").GetComponent<Button>().interactable = !busy && service?.IsReady == true;
        }

        public string DragonName(DragonBreederDragon dragon) => dragon == null ? "" : popupSource?.DisplayName(dragon) ?? dragon.speciesId;
        public Sprite Icon(DragonBreederDragon dragon) => dragon == null ? null : icons?.Dragon(dragon.speciesId + "_" + Stage(dragon));
        private static string Stage(DragonBreederDragon dragon) => int.TryParse(dragon.level, out int level) && level > 70 ? "adult" : level > 30 ? "child" : "baby";
        public Sprite Frame(string grade)
        {
            return emptyFrame;
        }

        private string Fingerprint => Snapshot == null ? "" : JsonUtility.ToJson(Snapshot);
        private void SetStatus(string value) { if (statusLabel != null) statusLabel.text = value; }
        private bool Valid(QuestRequest request)
        {
            if (!Ready || !screen.activeSelf) return false;
            if (request.action == QuestAction.ClaimAll || request.action == QuestAction.ClaimAllAd)
                return false; // Removed from the current UI; reject stale event bindings too.
            if (request.slot < 0 || request.slot >= slots.Length) return false;
            var state = Slot(request.slot);
            return request.action switch
            {
                QuestAction.Unlock => CanUnlock(request.slot, state.unlockCost > 0 ? state.unlockCost : QuestRules.UnlockCost(request.slot)),
                QuestAction.Assign => state.unlocked && request.dragonId != state.dragonId && CanSelect(request.slot, service.Data.FindDragon(request.dragonId)),
                QuestAction.Recall => state.unlocked && !string.IsNullOrEmpty(state.dragonId),
                QuestAction.Claim => state.unlocked && state.accruedGold > 0,
                QuestAction.ClaimAd => state.unlocked && state.accruedGold > 0 && Operations.CanClaimAd,
                _ => false
            };
        }

        public void Request(QuestAction action, int slot = -1, string dragonId = null)
        {
            if (executing || previewing) return;
            var request = new QuestRequest { action = action, slot = slot, dragonId = dragonId };
            if (!Valid(request)) return;
            var currencyOrigin = CurrencyFlow.Capture(action == QuestAction.Claim ? slots[slot].claimButton :
                action == QuestAction.ClaimAd ? slots[slot].adButton : action == QuestAction.Unlock ? slots[slot].unlockButton : slots[slot].selectButton);
            var provider = Operations;
            string snapshot = Fingerprint;
            int token = ++quoteVersion;
            previewing = true; Refresh(); SetStatus("내용을 확인하고 있습니다…");
            bool delivered = false;
            try
            {
                provider.Preview(request, quote =>
                {
                    if (this == null || delivered || token != quoteVersion) return;
                    delivered = true; previewing = false; Refresh();
                    if (provider != Operations || snapshot != Fingerprint || quote?.canExecute != true ||
                        string.IsNullOrEmpty(quote.quoteId) || !Valid(request) || quote.goldCost < 0 || quote.rewardGold < 0 ||
                        service.Data.Gold < quote.goldCost) { SetStatus("변경된 정보를 확인한 뒤 다시 시도해 주세요."); return; }
                    string heading = Heading(action);
                    if (action == QuestAction.Assign || action == QuestAction.Recall)
                    {
                        Execute(request, quote, provider, result => { if (!result.success) OperationDialog.ShowResult(this, result); }, currencyOrigin);
                        return;
                    }
                    if (action == QuestAction.Unlock || action == QuestAction.Claim || action == QuestAction.ClaimAd)
                    {
                        // These slot actions finish in place; provider/ad validation remains unchanged.
                        Execute(request, quote, provider, result => { }, currencyOrigin);
                        return;
                    }
                    long cost = quote.goldCost;
                    string quoteId = quote.quoteId;
                    string details = "슬롯 " + (slot + 1) + "\n";
                    if (action == QuestAction.Assign) details += DragonName(service.Data.FindDragon(dragonId)) + "\n";
                    details += quote.details;
                    string risk = action == QuestAction.Unlock ? "골드를 소모하여 슬롯을 영구 해금합니다." :
                        action == QuestAction.Recall ? "생산을 중단합니다. 누적 골드와 생산 시간은 유지됩니다." :
                        "교체 전까지 생산한 골드를 정산하고 남은 생산 시간에 새 드래곤을 적용합니다. 누적 골드와 시간은 초기화되지 않습니다.";
                    var dialog = OperationDialog.GetOrCreate(this);
                    if (dialog == null || !dialog.TryShowConfirmation(this, new OperationDialogRequest
                    {
                        currencyOrigin = currencyOrigin,
                        title = heading, details = details, consumption = cost > 0 ? "골드 " + cost.ToString("N0") : null,
                        risk = risk, confirmLabel = action == QuestAction.Unlock ? "해금하기" : "확인",
                        canConfirm = () => !executing && provider == Operations && snapshot == Fingerprint && Valid(request) &&
                            quote.goldCost == cost && quote.quoteId == quoteId && quote.canExecute && service.Data.Gold >= cost,
                        execute = done => Execute(request, quote, provider, done, currencyOrigin)
                    })) SetStatus("진행 중인 창을 닫은 뒤 다시 시도해 주세요.");
                });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                if (token == quoteVersion && !delivered) { previewing = false; SetStatus("정보를 확인하지 못했습니다."); Refresh(); }
            }
        }

        private void Execute(QuestRequest request, QuestQuote quote, QuestOperations provider, Action<OperationDialogResult> done, CurrencyFlow.Origin currencyOrigin = null)
        {
            if (executing || provider != Operations || !Valid(request))
            { done(OperationDialogResult.Unavailable("변경된 정보를 다시 확인해 주세요.")); return; }
            executing = true; pending = request; Refresh(); SetStatus("처리 중입니다…");
            bool completed = false;
            Action<QuestResult> finish = result =>
            {
                if (this == null || completed) return;
                completed = true; executing = false; pending = null;
                if (result?.success == true) candidateId = null;
                SetStatus(result?.message ?? "결과를 확인하지 못했습니다. 보유 내역을 확인해 주세요."); Refresh();
                done(new OperationDialogResult { success = result?.success == true, title = Heading(request.action) + " 결과", details = result?.message ?? "보유 내역을 확인해 주세요." });
            };
            try { using (CurrencyFlow.Use(currencyOrigin)) provider.Execute(request, quote.quoteId, finish); }
            catch (Exception exception) { Debug.LogException(exception, this); finish(new QuestResult { message = "결과를 확인하지 못했습니다. 보유 내역을 확인해 주세요." }); }
        }

        private static string Heading(QuestAction action) => action switch
        {
            QuestAction.Assign => "드래곤 파견", QuestAction.Recall => "드래곤 회수", QuestAction.Unlock => "슬롯 해금",
            QuestAction.ClaimAd => "광고 보상 수령", _ => "골드 획득"
        };
    }
}
