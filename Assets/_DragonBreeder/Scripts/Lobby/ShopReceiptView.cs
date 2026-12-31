using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ShopReceiptView : MonoBehaviour
    {
        public GameObject openingPanel, rewardPanel, lotteryPanel, lotteryBackground;
        public Image openingIcon;
        public TMP_Text title, message, lotteryPrize, lotteryHint, detailLabel, lotteryProbability;
        public Button skipOpening, closeButton, dismissButton, againButton, revealButton;
        public LotteryScratchSurface scratch;
        public RectTransform rewardsContent;
        public ShopRewardCell rewardPrefab;
        public RectTransform singleRewardsContent;
        public ShopRewardCell singleRewardPrefab;
        private readonly List<ShopRewardCell> singleCells = new List<ShopRewardCell>();
        public Sprite emptyFrame;
        public Sprite[] gradeFrames;
        public Action CloseRequested, DismissRequested, AgainRequested, LotteryRevealRequested;
        private readonly List<ShopRewardCell> cells = new List<ShopRewardCell>();
        private ShopPurchaseResult receipt;
        private float elapsed;
        private int revealedFrame;
        private bool canRepeat, lotterySettled, settlingLottery;
        private string revealLabel;
        public bool CanAcknowledge => receipt != null && (!openingPanel.activeSelf) &&
            (receipt.kind != ShopResultKind.Lottery || scratch.IsRevealed && lotterySettled && !settlingLottery);
        private void Awake()
        {
            if (lotteryBackground != null) lotteryBackground.SetActive(false);
            skipOpening.onClick.AddListener(RevealRewards);
            scratch.Revealed += OnLotteryRevealed;
            revealLabel = revealButton.GetComponentInChildren<TMP_Text>()?.text;
            revealButton.onClick.AddListener(() => { if (scratch.IsRevealed) OnLotteryRevealed(); });
            closeButton.onClick.AddListener(() => { if (Time.frameCount > revealedFrame && closeButton.interactable &&
                (receipt?.kind != ShopResultKind.Lottery || CanAcknowledge)) CloseRequested?.Invoke(); });
            dismissButton.onClick.AddListener(() => { if (Time.frameCount > revealedFrame && receipt?.kind != ShopResultKind.Lottery) DismissRequested?.Invoke(); });
            againButton.onClick.AddListener(() => { if (Time.frameCount > revealedFrame && againButton.interactable && CanAcknowledge) AgainRequested?.Invoke(); });
        }
        private void Update()
        {
            if (!openingPanel.activeSelf) return;
            elapsed += Time.unscaledDeltaTime;
            openingIcon.rectTransform.localScale = Vector3.one * (1 + .04f * Mathf.Sin(elapsed * 16));
            openingIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(elapsed * 24) * 4);
            if (elapsed >= 1.2f) RevealRewards();
        }
        public void Show(ShopPurchaseResult result, Sprite productIcon, bool canBuyAgain)
        {
            receipt = result; gameObject.SetActive(true); elapsed = 0; revealedFrame = Time.frameCount;
            bool lottery = result.kind == ShopResultKind.Lottery;
            if (lotteryBackground != null) lotteryBackground.SetActive(lottery);
            lotterySettled = false; settlingLottery = false;
            title.text = result.kind == ShopResultKind.Lottery ? "행운의 복권" : "획득 결과";
            message.text = result.kind == ShopResultKind.Lottery ? "우측 아래 은박을 긁어 당첨 결과를 확인하세요." : result.message ?? ""; detailLabel.text = "";
            openingPanel.SetActive(result.kind == ShopResultKind.Chest); rewardPanel.SetActive(false); lotteryPanel.SetActive(result.kind == ShopResultKind.Lottery);
            if (result.kind == ShopResultKind.Chest) openingPanel.transform.SetAsLastSibling();
            canRepeat = canBuyAgain; closeButton.interactable = dismissButton.interactable = !lottery;
            dismissButton.gameObject.SetActive(!lottery);
            againButton.interactable = canBuyAgain && result.kind == ShopResultKind.Purchase;
            againButton.GetComponentInChildren<TMP_Text>().text = result.kind == ShopResultKind.Chest ? "다시 열기" : "다시 구매";
            againButton.gameObject.SetActive(result.kind != ShopResultKind.Purchase);
            if (result.kind == ShopResultKind.Chest)
            {
                openingIcon.sprite = productIcon; openingIcon.rectTransform.localScale = Vector3.one;
                string highest = (result.rewards ?? Array.Empty<ShopReward>()).OrderByDescending(r => Rank(r.grade)).FirstOrDefault()?.grade;
                GradeEffectController.Apply(openingIcon, highest, true);
                title.text = "고대 유물 만물상자";
            }
            else if (result.kind == ShopResultKind.Lottery)
            {
                if (lotteryProbability != null) lotteryProbability.text = LocalLottery.ProbabilityText;
                lotteryPrize.text = result.lotteryRank + "등\n" + result.lotteryGold.ToString("N0") + " G";
                lotteryHint.text = "복권 우측 아래 은박을 긁어 주세요. (30% 자동 공개)";
                scratch.ResetSurface(); revealButton.gameObject.SetActive(false);
                var label = revealButton.GetComponentInChildren<TMP_Text>(); if (label != null) label.text = revealLabel;
                if (result.lotteryRevealed && !result.lotteryPayoutPending) {
                    scratch.Reveal(false); CompleteLotteryReveal(new ShopLotteryRevealResult { success = true, result = result }, canBuyAgain);
                }
            }
            else RevealRewards();
        }
        public void RevealRewards()
        {
            if (receipt == null || receipt.kind == ShopResultKind.Lottery) return;
            openingPanel.SetActive(false); rewardPanel.SetActive(true); revealedFrame = Time.frameCount;
            againButton.interactable = canRepeat;
            var rewards = receipt.rewards ?? Array.Empty<ShopReward>();
            bool single = rewards.Length == 1 && singleRewardsContent != null && singleRewardPrefab != null;
            rewardsContent.gameObject.SetActive(!single);
            if (singleRewardsContent != null) singleRewardsContent.gameObject.SetActive(single);
            var target = single ? singleRewardsContent : rewardsContent;
            var template = single ? singleRewardPrefab : rewardPrefab;
            var visibleCells = single ? singleCells : cells;
            while (visibleCells.Count < rewards.Length)
            {
                var cell = Instantiate(template, target); visibleCells.Add(cell);
            }
            for (int i = 0; i < visibleCells.Count; i++)
            {
                var cell = visibleCells[i]; cell.gameObject.SetActive(i < rewards.Length); if (i >= rewards.Length) continue;
                var reward = rewards[i]; int rank = Rank(reward.grade);
                cell.Render(reward, emptyFrame, rewards.Length == 1);
                cell.button.onClick.RemoveAllListeners(); cell.button.onClick.AddListener(() => detailLabel.text = reward.name + "\n" + reward.details);
            }
        }
        private void OnLotteryRevealed()
        {
            if (receipt == null || lotterySettled || settlingLottery) return;
            revealedFrame = Time.frameCount; settlingLottery = true;
            lotteryHint.text = "당첨금을 반영하고 있습니다."; revealButton.gameObject.SetActive(false);
            closeButton.interactable = dismissButton.interactable = againButton.interactable = false;
            LotteryRevealRequested?.Invoke();
        }
        public void CompleteLotteryReveal(ShopLotteryRevealResult result, bool canBuyAgain)
        {
            settlingLottery = false; lotterySettled = result?.success == true;
            if (lotterySettled && result.result != null) receipt = result.result;
            canRepeat = canBuyAgain; revealedFrame = Time.frameCount;
            lotteryHint.text = lotterySettled ? "당첨금이 반영되었습니다." : result?.message ?? "당첨금을 다시 확인해 주세요.";
            message.text = lotterySettled ? receipt?.message ?? "" : "당첨금 반영 전에는 복권을 확인 완료할 수 없습니다.";
            closeButton.interactable = CanAcknowledge;
            dismissButton.interactable = false;
            againButton.interactable = CanAcknowledge && canRepeat;
            revealButton.gameObject.SetActive(!lotterySettled);
            if (!lotterySettled) { var label = revealButton.GetComponentInChildren<TMP_Text>(); if (label != null) label.text = "다시 확인"; }
        }
        public void SetAcknowledging(bool busy)
        { closeButton.interactable = !busy && (receipt?.kind != ShopResultKind.Lottery || CanAcknowledge);
            dismissButton.interactable = !busy && receipt?.kind != ShopResultKind.Lottery;
            againButton.interactable = !busy && canRepeat && CanAcknowledge; }
        public void Hide() { gameObject.SetActive(false); receipt = null; }
        private static int Rank(string grade) => grade switch { "D" => 0, "C" => 1, "B" => 2, "A" => 3, "S" => 4, _ => -1 };
    }
}
