#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DragonBreeder.Backend;
using DragonBreeder.Lobby;
namespace DragonBreeder.Testing
{
    public sealed class OfflineShopOperations : ShopOperations
    {
        OfflineUiSession S => OfflineUiSession.Instance;
        ShopCatalog catalog;
        readonly ShopState state = new ShopState { ready = true };
        readonly Dictionary<string, (string product, string revision, long price)> quotes = new Dictionary<string, (string, string, long)>();
        int shopRevision;
        readonly Dictionary<string, ShopPurchaseResult> requests = new Dictionary<string, ShopPurchaseResult>();
        readonly Dictionary<string, int> purchases = new Dictionary<string, int>();
        readonly Dictionary<string, double> passExpiries = new Dictionary<string, double>();
        readonly List<(long start, int days, int daily, int claimed)> passDays = new List<(long, int, int, int)>();
        long dailyKey;
        float nextRefresh;
        long KstDay => (long)Math.Floor((S.TestUtcSeconds + 9 * 3600) / 86400);
        public int LotteryRank = 2;
        public override ShopState Snapshot { get { state.revision = "offline-shop-" + shopRevision + ":" + S.Gold + ":" + S.Ruby; return state; } }
        void Awake()
        {
            catalog = GetComponent<ShopScreenController>().catalog;
            state.ready = string.IsNullOrEmpty(GetComponent<ShopScreenController>().CatalogError);
            state.products = catalog.products.Select(p => new ShopProductState { productId = p.id, available = true, hasPrice = true, price = p.referencePrice,
                localizedPrice = p.referenceCashPrice, firstPurchase = p.firstPurchaseMultiplier > 1,
                dailyLimit = p.dailyLimit, remainingDaily = p.dailyLimit }).ToArray();
            dailyKey = KstDay; RefreshTemporal();
        }
        void OnEnable() { S.Changed += SessionChanged; }
        void OnDisable() { if (S != null) S.Changed -= SessionChanged; }
        void SessionChanged() { RefreshTemporal(); NotifyChanged(); }
        void Update() { if (UnityEngine.Time.unscaledTime < nextRefresh) return; nextRefresh = UnityEngine.Time.unscaledTime + 1; if (RefreshTemporal()) NotifyChanged(); }
        bool RefreshTemporal()
        {
            if (catalog == null) return false;
            bool changed = false, newDay = dailyKey != KstDay; dailyKey = KstDay;
            foreach (var p in catalog.products)
            {
                var ps = state.products.First(x => x.productId == p.id);
                if (newDay && ps.remainingDaily != p.dailyLimit) { ps.remainingDaily = p.dailyLimit; changed = true; }
                int count = purchases.TryGetValue(p.id, out int value) ? value : 0;
                bool available = p.accountPurchaseLimit < 0 || count < p.accountPurchaseLimit;
                bool active = passExpiries.TryGetValue(p.id, out double expiry) && S.TestUtcSeconds < expiry;
                if (ps.available != available || ps.activePass != active) changed = true;
                long claim = p.id == "ruby_pass" ? passDays.Sum(pass => Math.Max(0, Math.Min(pass.days, KstDay - pass.start + 1) - pass.claimed) * pass.daily) : 0;
                bool ticket = p.id == "chest_eleven" && S.ChestElevenTickets > 0;
                long price = claim > 0 || ticket ? 0 : p.referencePrice;
                if (ps.claimableRuby != claim || ps.useTicket != ticket || ps.price != price) changed = true;
                ps.claimableRuby = claim; ps.useTicket = ticket; ps.ticketCount = S.ChestElevenTickets; ps.price = price;
                ps.available = available; ps.activePass = active;
                ps.notice = p.accountPurchaseLimit > 1 ? "구매 " + count + " / " + p.accountPurchaseLimit : "";
            }
            if (changed) shopRevision++;
            return changed;
        }
        bool CanBuy(ShopProduct p, ShopProductState ps) => p != null && ps.available && (!p.oneTime || !ps.purchased) && (!ps.activePass || ps.claimableRuby > 0) &&
            (ps.remainingDaily != 0) &&
            state.pendingResult == null && (p.priceCurrency != ShopCurrency.Advertisement || ps.remainingDaily > 0) &&
            (ps.claimableRuby > 0 || ps.useTicket || p.priceCurrency != ShopCurrency.Gold || S.Gold >= ps.price) && (p.priceCurrency != ShopCurrency.Ruby || S.Ruby >= ps.price);
        public override void Preview(string id, Action<ShopQuote> done)
        {
            RefreshTemporal();
            var p = catalog.products.FirstOrDefault(x => x.id == id); var ps = state.products.FirstOrDefault(x => x.productId == id); string quoteId = Guid.NewGuid().ToString("N");
            quotes[quoteId] = (id, Snapshot.revision, ps?.price ?? 0); done(new ShopQuote { canExecute = ps != null && CanBuy(p, ps), quoteId = quoteId, revision = Snapshot.revision, price = ps?.price ?? 0,
                currency = ps?.claimableRuby > 0 || ps?.useTicket == true ? ShopCurrency.Gold : p?.priceCurrency ?? ShopCurrency.Gold, localizedPrice = ps?.localizedPrice, details = "" });
        }
        public override void Execute(string id, string quoteId, string requestId, Action<ShopPurchaseResult> done)
        {
            if (requests.TryGetValue(requestId, out var previous)) { done(previous); return; }
            RefreshTemporal();
            var p = catalog.products.FirstOrDefault(x => x.id == id); var ps = state.products.FirstOrDefault(x => x.productId == id);
            if (ps == null || !quotes.TryGetValue(quoteId, out var q) || q.product != id || q.revision != Snapshot.revision || q.price != ps.price || !CanBuy(p, ps)) { done(new ShopPurchaseResult { message = "새 상품 확인이 필요합니다." }); return; }
            quotes.Remove(quoteId);
            bool claim = ps.claimableRuby > 0, ticket = ps.useTicket;
            if (!S.Succeed || p.priceCurrency == ShopCurrency.Advertisement && S.CancelAds && !ps.adFree) { done(new ShopPurchaseResult { message = "구매 또는 광고가 취소되었습니다." }); return; }
            int rank = Math.Max(1, Math.Min(4, LotteryRank));
            long multiplier = ps.firstPurchase ? p.firstPurchaseMultiplier : 1;
            long grantGold = claim ? 0 : p.rewardType == ShopRewardType.Lottery ? p.lotteryGold[rank - 1] : p.rewardGold * multiplier;
            long grantRuby = claim ? ps.claimableRuby : p.rewardRuby * multiplier;
            long finalGold = S.Gold - (p.priceCurrency == ShopCurrency.Gold ? ps.price : 0) + (p.rewardType == ShopRewardType.Lottery ? 0 : grantGold);
            long finalRuby = S.Ruby - (p.priceCurrency == ShopCurrency.Ruby ? ps.price : 0) + grantRuby;
            if (finalGold < 0 || finalGold > int.MaxValue || finalRuby < 0 || finalRuby > int.MaxValue ||
                (long)S.ChestElevenTickets + p.chestElevenTicketCount > int.MaxValue)
            { done(new ShopPurchaseResult { message = "보유 한도를 확인해 주세요." }); return; }
            if (!S.Spend(p.priceCurrency == ShopCurrency.Gold ? ps.price : 0, p.priceCurrency == ShopCurrency.Ruby ? ps.price : 0)) { done(new ShopPurchaseResult { message = "재화 부족" }); return; }
            var rewards = new List<ShopReward>();
            var result = new ShopPurchaseResult { success = true, transactionId = "offline-" + Guid.NewGuid().ToString("N"), productId = id, message = "구매가 완료되었습니다.", kind = ShopResultKind.Purchase };
            if (p.rewardType == ShopRewardType.Draw)
            {
                result.kind = ShopResultKind.Chest;
                for (int i = 0; i < p.drawCount; i++)
                {
                    string grade = i == 0 ? "A" : OfflineUiSession.Grades[i % 5];
                    if (i < p.guaranteedMinCount && S.Rank(grade) < S.Rank(p.guaranteedMinGrade)) grade = p.guaranteedMinGrade;
                    if (i % 4 == 0) { var equipment = new DragonBreederEquipment { instanceId = "test-loot-" + Guid.NewGuid().ToString("N"), itemType = "Sword", equipmentSlot = "Weapon", grade = grade, enhancementLevel = "0", options = new[] { new DragonBreederEquipmentOption { id = "ATK_PERCENT", value = "1" } } }; S.Equipment.Add(equipment); rewards.Add(new ShopReward { name = grade + "등급 검", grade = grade, quantity = 1, icon = S.Icons.EquipmentFor("Sword", grade), details = "인벤토리에서 확인할 수 있습니다." }); }
                    else if (i % 4 == 1) { S.Resources.eggs.First(e => e.grade == grade).quantity++; rewards.Add(new ShopReward { name = grade + "등급 순정 알", grade = grade, quantity = 1, icon = p.icon, details = "둥지에서 확인할 수 있습니다." }); }
                    else if (i % 4 == 2) { S.Resources.minerals.First(e => e.grade == grade).quantity += 10; rewards.Add(new ShopReward { name = grade + "등급 광석", grade = grade, quantity = 10, icon = GetComponent<ShopScreenController>().rubyIcon, details = "인벤토리에서 확인할 수 있습니다." }); }
                    else { var entry = S.ResearchCatalog.entries[i % S.ResearchCatalog.entries.Length]; S.Resources.scrollFragments.First(e => e.resourceId == entry.id).quantity += 10; rewards.Add(new ShopReward { name = entry.displayName + " 조각", grade = entry.grade, quantity = 10, icon = entry.icon, details = "연구소에서 확인할 수 있습니다." }); }
                }
            }
            else if (p.rewardType == ShopRewardType.Lottery)
            {
                result.kind = ShopResultKind.Lottery; result.lotteryRank = rank; result.lotteryGold = grantGold; result.canInstantReveal = ps.canInstantReveal; ps.canInstantReveal = true;
                result.purchaseGold = ps.price; result.lotteryPayoutPending = true;
            }
            if (p.rewardType != ShopRewardType.Lottery)
            {
                if (grantGold > 0) rewards.Add(FundsReward(grantGold, false));
                if (grantRuby > 0) rewards.Add(FundsReward(grantRuby, true));
                if (!claim && p.chestElevenTicketCount > 0) rewards.Add(new ShopReward { name = "11회 뽑기권", quantity = p.chestElevenTicketCount, icon = p.icon, details = "상점 11회 열기에서 사용할 수 있습니다." });
            }
            S.AddFunds(p.rewardType == ShopRewardType.Lottery ? 0 : grantGold, grantRuby); S.AddChestElevenTickets(ticket ? -1 : p.chestElevenTicketCount); if (!claim) ps.firstPurchase = false;
            if (claim) {
                for (int n = 0; n < passDays.Count; n++) { var pass = passDays[n]; passDays[n] = (pass.start, pass.days, pass.daily, (int)Math.Max(pass.claimed, Math.Min(pass.days, KstDay - pass.start + 1))); }
            }
            if (!claim && p.rewardType == ShopRewardType.Pass) {
                passExpiries[p.id] = (KstDay + p.durationDays) * 86400 - 9 * 3600;
                passDays.Add((KstDay, p.durationDays, p.dailyRuby, 0));
            }
            if (p.rewardType == ShopRewardType.Entitlement) foreach (var ad in state.products) ad.adFree = true;
            if (!claim && ps.remainingDaily >= 0) ps.remainingDaily--;
            if (!claim) purchases[p.id] = (purchases.TryGetValue(p.id, out int bought) ? bought : 0) + 1;
            if (p.oneTime) ps.purchased = true;
            RefreshTemporal();
            result.rewards = rewards.ToArray(); requests[requestId] = result; state.pendingResult = result; shopRevision++;
            S.Publish("상점 모의 구매 " + p.displayName); done(result);
        }
        ShopReward FundsReward(long count, bool ruby) => new ShopReward { name = ruby ? "루비" : "골드", quantity = count, icon = ruby ? GetComponent<ShopScreenController>().rubyIcon : GetComponent<ShopScreenController>().goldIcon, details = "보유 재화에 반영되었습니다." };
        public override void RecoverPending(string id, Action<ShopRecoveryResult> done) => done(new ShopRecoveryResult { resolved = true, result = state.pendingResult });
        public override void Acknowledge(string id, Action<bool> done) { bool valid = state.pendingResult?.transactionId == id && !state.pendingResult.lotteryPayoutPending; if (valid) { state.pendingResult = null; shopRevision++; } done(valid); }
        public override void RevealLottery(string id, Action<ShopLotteryRevealResult> done)
        {
            var result = state.pendingResult;
            if (result?.transactionId != id || result.kind != ShopResultKind.Lottery) { done(new ShopLotteryRevealResult()); return; }
            bool newlyPaid = result.lotteryPayoutPending;
            if (newlyPaid && (long)S.Gold + result.lotteryGold > int.MaxValue) { done(new ShopLotteryRevealResult { message = "보유 골드 한도를 초과합니다." }); return; }
            result.lotteryRevealed = true; result.lotteryPayoutPending = false;
            result.message = "당첨금이 반영되었습니다.";
            if (newlyPaid) { S.AddFunds(result.lotteryGold, 0); shopRevision++; S.Publish("복권 당첨금 반영"); }
            done(new ShopLotteryRevealResult { success = true, newlyPaid = newlyPaid, result = result });
        }
        public void ResetDailyLimits() { foreach (var p in state.products) p.remainingDaily = p.dailyLimit; shopRevision++; S.Publish("테스트 광고 일일 횟수 초기화"); }
    }
}
#endif
