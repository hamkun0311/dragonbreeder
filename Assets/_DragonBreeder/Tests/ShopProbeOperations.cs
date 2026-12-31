#if UNITY_EDITOR
using System;
using System.Linq;
using DragonBreeder.Lobby;
// In-memory Play Mode probe only. Never authored into a scene or build.
public sealed class ShopProbeOperations : ShopOperations
{
    public ShopState state = new ShopState { ready = true, revision = "probe-1" };
    public ShopCatalog catalog;
    public int previews, executions, acknowledgments, recoveries, snapshotReads;
    public string lastRequest;
    public bool deferPreview, failAcknowledgment, ambiguous, invalidGuarantee;
    public Action<ShopQuote> delayed;
    public ShopQuote quote;
    public override ShopState Snapshot { get { snapshotReads++; return state; } }
    public void Seed(ShopCatalog source)
    {
        catalog = source; state.products = source.products.Select(p => new ShopProductState { productId = p.id, available = true, hasPrice = true,
            price = p.referencePrice, localizedPrice = p.referenceCashPrice, remainingDaily = p.id == "chest_daily" ? 1 : 3,
            dailyLimit = p.id == "chest_daily" ? 1 : 3, firstPurchase = p.priceCurrency == ShopCurrency.Cash && p.rubyPage }).ToArray();
        NotifyChanged();
    }
    public override void Preview(string id, Action<ShopQuote> done)
    {
        previews++; var p = catalog.products.Single(x => x.id == id); var s = state.products.Single(x => x.productId == id);
        quote = new ShopQuote { canExecute = true, quoteId = "quote-" + previews, revision = state.revision, currency = p.priceCurrency, price = s.price, localizedPrice = s.localizedPrice };
        if (deferPreview) delayed = done; else { done(quote); done(quote); }
    }
    public override void Execute(string id, string quoteId, string requestId, Action<ShopPurchaseResult> done)
    {
        executions++; lastRequest = requestId; if (ambiguous) { done(new ShopPurchaseResult { needsRecovery = true }); return; }
        var p = catalog.products.Single(x => x.id == id);
        var result = new ShopPurchaseResult { success = true, transactionId = "transaction-" + executions, productId = id, message = "테스트 결과 · 실제 지급 없음",
            kind = p.category == ShopCategory.Lottery ? ShopResultKind.Lottery : p.category == ShopCategory.Chest ? ShopResultKind.Chest : ShopResultKind.Purchase,
            lotteryRank = 2, lotteryGold = 2000, canInstantReveal = state.products.Single(x => x.productId == id).canInstantReveal,
            rewards = Enumerable.Range(0, Math.Max(1, p.drawCount)).Select(i => new ShopReward { name = "보상 " + (i + 1), grade = i == 0 && !invalidGuarantee ? "A" : "D", quantity = 1, icon = p.icon, details = "서버 결과 표시 검증" }).ToArray() };
        state.pendingResult = result; done(result); done(result);
    }
    public override void RecoverPending(string id, Action<ShopRecoveryResult> done)
    { recoveries++; done(new ShopRecoveryResult { resolved = true, result = state.pendingResult }); }
    public override void Acknowledge(string id, Action<bool> done)
    { acknowledgments++; if (!failAcknowledgment) state.pendingResult = null; done(!failAcknowledgment); done(!failAcknowledgment); }
}
#endif
