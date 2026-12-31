using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    public enum ShopCategory { Chest, Lottery, Currency, Special }
    public enum ShopCurrency { Gold, Ruby, Cash, Advertisement }
    [Serializable]
    public sealed class ShopProduct
    {
        public string id, displayName;
        [TextArea] public string description;
        public ShopCategory category;
        public ShopCurrency priceCurrency;
        public bool rubyPage, oneTime;
        public long referencePrice;
        public string referenceCashPrice;
        public int drawCount;
        public Sprite icon;
        public ShopRewardType rewardType;
        public long rewardGold, rewardRuby, totalRuby;
        public int chestElevenTicketCount, firstPurchaseMultiplier = 1;
        public int dailyLimit = -1, accountPurchaseLimit = -1, durationDays, dailyRuby;
        public string guaranteedMinGrade;
        public int guaranteedMinCount;
        public long[] lotteryGold = Array.Empty<long>();
    }
    public enum ShopRewardType { Draw, Lottery, Currency, Package, Pass, Entitlement }
    [CreateAssetMenu(menuName = "DragonBreeder/Shop Catalog")]
    public sealed class ShopCatalog : ScriptableObject
    {
        public ShopProduct[] products = Array.Empty<ShopProduct>();
    }
}
