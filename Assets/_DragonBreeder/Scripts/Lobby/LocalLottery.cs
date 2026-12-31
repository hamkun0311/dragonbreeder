using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace DragonBreeder.Lobby
{
    // Shares the Forge local economy commit. No HTTP or Unity presentation randomness.
    public sealed class LocalLottery
    {
        public const string DocumentKey = "DB_LocalLottery_v1";
        public const string ProbabilityText = "1등 1% · 2등 5% · 3등 30% · 4등 64%";
        [Serializable] public sealed class Ledger
        {
            public int schemaVersion = 2;
            public long revision;
            public ShopPurchaseResult pendingResult;
            public Entry[] receipts = Array.Empty<Entry>();
        }
        [Serializable] public sealed class Entry
        {
            public string requestId, productId, quoteId;
            public bool acknowledged;
            public ShopPurchaseResult result;
        }
        private readonly ShopProduct[] products;
        private readonly string version;
        private readonly Func<string> document;
        private readonly Func<int> gold;
        private readonly Func<bool> ready;
        private readonly Func<string, long, bool> save;
        private readonly Func<double> random;
        private readonly Dictionary<string, (string product, string revision)> quotes = new Dictionary<string, (string, string)>();
        private readonly Dictionary<string, (string product, string quote, ShopPurchaseResult result)> prepared = new Dictionary<string, (string, string, ShopPurchaseResult)>();
        public LocalLottery(ShopProduct[] products, string version, Func<string> document, Func<int> gold,
            Func<bool> ready, Func<string, long, bool> save, Func<double> random)
        { this.products = products; this.version = version; this.document = document; this.gold = gold; this.ready = ready; this.save = save; this.random = random; }
        private Ledger Read()
        {
            string json = document();
            var value = string.IsNullOrEmpty(json) ? new Ledger() : JsonConvert.DeserializeObject<Ledger>(json);
            if (value == null || (value.schemaVersion != 1 && value.schemaVersion != 2) || value.revision < 0 || value.receipts == null || value.receipts.Length > 8 ||
                value.receipts.Any(r => r == null || r.result == null || !r.result.success || string.IsNullOrEmpty(r.requestId)) ||
                value.receipts.Select(r => r.requestId).Distinct().Count() != value.receipts.Length ||
                value.pendingResult != null && (!value.pendingResult.success || !value.receipts.Any(r => r.requestId == value.pendingResult.transactionId && !r.acknowledged)))
                throw new InvalidOperationException("복권 저장 기록을 확인할 수 없습니다.");
            // Version 1 paid at purchase. Missing payout flags mean already paid.
            value.schemaVersion = 2;
            return value;
        }
        public bool IsLottery(string id) => products.Any(p => p.id == id && p.rewardType == ShopRewardType.Lottery);
        private ShopProduct Product(string id) => products.FirstOrDefault(p => p.id == id && p.rewardType == ShopRewardType.Lottery);
        private static bool Supported(ShopProduct p) => p != null && p.priceCurrency == ShopCurrency.Gold && p.referencePrice >= 0 &&
            p.dailyLimit == -1 && p.accountPurchaseLimit == -1 && p.lotteryGold?.Length == 4 && p.lotteryGold.All(n => n >= 0 && n <= int.MaxValue);
        private string Revision(Ledger doc) => version + ":local-lottery:" + doc.revision + ":" + gold();
        public ShopState Snapshot()
        {
            try {
                var doc = Read();
                return new ShopState { ready = ready(), revision = Revision(doc), catalogVersion = version, pendingResult = doc.pendingResult,
                    products = products.Where(p => p.rewardType == ShopRewardType.Lottery).Select(p => new ShopProductState {
                        productId = p.id, available = ready() && Supported(p), hasPrice = Supported(p), price = p.referencePrice,
                        remainingDaily = -1, notice = Supported(p) ? "" : "복권 상품 설정을 확인해 주세요." }).ToArray() };
            } catch (Exception e) { return new ShopState { notice = e.Message, needsRecovery = true }; }
        }
        public ShopQuote Preview(string id)
        {
            var doc = Read(); var p = Product(id);
            string idQuote = Guid.NewGuid().ToString("N"), revision = Revision(doc);
            bool can = ready() && Supported(p) && doc.pendingResult == null && gold() >= p.referencePrice;
            if (can) { if (quotes.Count >= 32) quotes.Clear(); quotes[idQuote] = (id, revision); }
            return new ShopQuote { canExecute = can, quoteId = can ? idQuote : null, revision = revision,
                currency = ShopCurrency.Gold, price = p?.referencePrice ?? 0, details = "" };
        }
        public static int Rank(double roll)
        {
            if (double.IsNaN(roll) || roll < 0 || roll >= 1) throw new ArgumentOutOfRangeException(nameof(roll));
            return roll < 0.01 ? 1 : roll < 0.06 ? 2 : roll < 0.36 ? 3 : 4;
        }
        public ShopPurchaseResult Execute(string id, string quoteId, string requestId)
        {
            var doc = Read(); var p = Product(id);
            var previous = doc.receipts.FirstOrDefault(r => r.requestId == requestId);
            if (previous != null) {
                if (previous.productId != id || previous.quoteId != quoteId) return Fail("거래 정보가 일치하지 않습니다.");
                return previous.acknowledged ? Fail("이미 확인한 거래입니다.") : previous.result;
            }
            if (string.IsNullOrEmpty(requestId) || requestId.Length > 80 || !ready() || !Supported(p) || doc.pendingResult != null ||
                quoteId == null || !quotes.TryGetValue(quoteId, out var quote) || quote.product != id || quote.revision != Revision(doc) || gold() < p.referencePrice)
                return Fail("복권 상품과 보유 골드를 다시 확인해 주세요.");
            ShopPurchaseResult result;
            if (prepared.TryGetValue(requestId, out var staged)) {
                if (staged.product != id || staged.quote != quoteId) return Fail("거래 정보가 일치하지 않습니다.");
                result = staged.result;
            } else {
                int rank = Rank(random()); long prizeDraw = p.lotteryGold[rank - 1];
                result = new ShopPurchaseResult { success = true, transactionId = requestId, productId = id,
                    kind = ShopResultKind.Lottery, lotteryRank = rank, lotteryGold = prizeDraw, canInstantReveal = false,
                    purchaseGold = p.referencePrice, lotteryPayoutPending = true,
                    message = "구매가 완료되었습니다.", rewards = new[] { new ShopReward { name = "골드", quantity = prizeDraw } } };
                if (prepared.Count >= 32) return Fail("진행 중인 복권 거래를 확인해 주세요.");
                prepared[requestId] = (id, quoteId, result);
            }
            long delta = -p.referencePrice;
            if ((long)gold() + delta < 0 || (long)gold() + delta > int.MaxValue) { prepared.Remove(requestId); return Fail("보유 골드 한도를 초과합니다."); }
            doc.revision = checked(doc.revision + 1); doc.pendingResult = result;
            doc.receipts = doc.receipts.Concat(new[] { new Entry { requestId = requestId, productId = id, quoteId = quoteId, result = result } }).Reverse().Take(8).Reverse().ToArray();
            if (!save(JsonConvert.SerializeObject(doc), delta)) return Fail("복권 결과를 반영하지 못했습니다. 다시 시도해 주세요.");
            quotes.Remove(quoteId);
            prepared.Remove(requestId);
            return result;
        }
        public bool Owns(string transactionId) => !string.IsNullOrEmpty(transactionId) && Read().receipts.Any(r => r.requestId == transactionId);
        public ShopRecoveryResult Recover() => new ShopRecoveryResult { resolved = true, result = Read().pendingResult };
        public ShopLotteryRevealResult Reveal(string transactionId)
        {
            var doc = Read(); var entry = doc.receipts.FirstOrDefault(r => r.requestId == transactionId);
            if (entry == null || entry.acknowledged || doc.pendingResult?.transactionId != transactionId)
                return new ShopLotteryRevealResult { message = "복권 결과를 확인할 수 없습니다." };
            var result = entry.result;
            if (result.lotteryRevealed && !result.lotteryPayoutPending)
                return new ShopLotteryRevealResult { success = true, result = result };
            if (!ready()) return new ShopLotteryRevealResult { message = "잠시 후 당첨금을 다시 확인해 주세요." };
            long delta = result.lotteryPayoutPending ? result.lotteryGold : 0;
            if (delta < 0 || (long)gold() + delta > int.MaxValue)
                return new ShopLotteryRevealResult { message = "보유 골드 한도를 초과합니다. 골드를 사용한 뒤 다시 확인해 주세요." };
            bool newlyPaid = result.lotteryPayoutPending;
            result.lotteryPayoutPending = false; result.lotteryRevealed = true;
            result.message = "당첨금이 반영되었습니다.";
            doc.pendingResult = result; doc.revision = checked(doc.revision + 1);
            if (!save(JsonConvert.SerializeObject(doc), delta))
                return new ShopLotteryRevealResult { message = "당첨금을 반영하지 못했습니다. 다시 확인해 주세요." };
            return new ShopLotteryRevealResult { success = true, newlyPaid = newlyPaid, result = result };
        }
        public bool Acknowledge(string transactionId)
        {
            var doc = Read(); var receipt = doc.receipts.FirstOrDefault(r => r.requestId == transactionId);
            if (receipt == null) return false;
            if (receipt.acknowledged) return true;
            if (!ready() || doc.pendingResult?.transactionId != transactionId || receipt.result.lotteryPayoutPending) return false;
            receipt.acknowledged = true; doc.pendingResult = null; doc.revision = checked(doc.revision + 1);
            return save(JsonConvert.SerializeObject(doc), 0);
        }
        private static ShopPurchaseResult Fail(string message) => new ShopPurchaseResult { message = message };
    }
}
