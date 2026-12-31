using TMPro;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class ShopProductCard : MonoBehaviour
    {
        public Image icon, priceIcon;
        public TMP_Text title, description, price, notice, actionLabel, badge;
        public Button buyButton;
        public void Render(ShopProduct product, ShopProductState state, Sprite goldIcon, Sprite rubyIcon, bool canBuy)
        {
            title.text = product.displayName; description.text = Summary(product, state);
            icon.sprite = product.icon; icon.enabled = icon.sprite != null;
            priceIcon.sprite = product.priceCurrency == ShopCurrency.Gold ? goldIcon : product.priceCurrency == ShopCurrency.Ruby ? rubyIcon : null;
            priceIcon.enabled = priceIcon.sprite != null;
            price.text = product.priceCurrency == ShopCurrency.Cash ? state?.localizedPrice ?? product.referenceCashPrice :
                product.priceCurrency == ShopCurrency.Advertisement ? "무료" : (state?.hasPrice == true ? state.price : product.referencePrice).ToString("N0");
            badge.text = state?.firstPurchase == true ? "첫 구매 " + product.firstPurchaseMultiplier + "배" : state?.activePass == true ? "이용 중" : product.oneTime && state?.purchased == true ? "구매 완료" : "";
            badge.gameObject.SetActive(!string.IsNullOrEmpty(badge.text));
            notice.text = state?.notice ?? "";
            actionLabel.text = product.priceCurrency == ShopCurrency.Advertisement ? state?.remainingDaily == 0 ? "오늘 보상 완료" :
                (state?.adFree == true ? "무료로 받기" : "광고 보고 받기") + (state != null && state.remainingDaily >= 0 && state.dailyLimit > 0 ? " (" + (state.dailyLimit - state.remainingDaily) + "/" + state.dailyLimit + ")" : "") :
                product.category == ShopCategory.Chest ? "열기" : "구매";
            if (state?.claimableRuby > 0) { actionLabel.text = "루비 수령"; price.text = state.claimableRuby.ToString("N0") + " 루비"; priceIcon.enabled = false; }
            else if (state?.useTicket == true) { actionLabel.text = "이용권 사용"; price.text = "이용권 " + state.ticketCount + "장"; priceIcon.enabled = false; }
            buyButton.interactable = canBuy;
        }
        private static string Summary(ShopProduct p, ShopProductState state)
        {
            if (p.rewardType == ShopRewardType.Draw) return p.drawCount + "개 획득 · 장비/알/광석/스크롤" +
                (p.guaranteedMinCount > 0 ? "\n" + p.guaranteedMinGrade + "등급 이상 " + p.guaranteedMinCount + "개 확정" : "");
            if (p.rewardType == ShopRewardType.Lottery) return "최고 " + p.lotteryGold.Max().ToString("N0") + " 골드 · 긁어서 당첨 확인";
            if (p.rewardType == ShopRewardType.Pass) return "즉시 " + p.rewardRuby.ToString("N0") + " + 매일 " + p.dailyRuby + " × " + p.durationDays + "일\n총 " + p.totalRuby.ToString("N0") + " 루비";
            if (p.rewardType == ShopRewardType.Entitlement) return "영구 광고 제거 + " + p.rewardRuby.ToString("N0") + " 루비";
            var rewards = new List<string>();
            if (p.rewardGold > 0) rewards.Add(p.rewardGold.ToString("N0") + " 골드");
            if (p.rewardRuby > 0) rewards.Add(p.rewardRuby.ToString("N0") + " 루비" +
                (state?.firstPurchase == true ? " (첫 구매 " + (p.rewardRuby * p.firstPurchaseMultiplier).ToString("N0") + ")" : ""));
            if (p.chestElevenTicketCount > 0) rewards.Add("11회 이용권 " + p.chestElevenTicketCount + "장");
            return string.Join(" + ", rewards);
        }
    }
}
