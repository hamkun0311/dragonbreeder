using System;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    [Serializable] public sealed class ShopProductState
    {
        public string productId, localizedPrice, notice;
        public bool available, hasPrice, purchased, activePass, firstPurchase, adFree;
        public long price;
        public int remainingDaily = -1, dailyLimit;
        public bool canInstantReveal;
        public long claimableRuby;
        public bool useTicket;
        public int ticketCount;
    }
    [Serializable] public sealed class ShopState
    {
        public bool ready, needsRecovery;
        public string revision, notice, catalogVersion;
        public ShopProductState[] products = Array.Empty<ShopProductState>();
        public ShopPurchaseResult pendingResult;
    }
    [Serializable] public sealed class ShopQuote
    {
        public bool canExecute;
        public string quoteId, revision, details, localizedPrice;
        public ShopCurrency currency;
        public long price;
    }
    public static class ShopConfirmationQuote
    {
        // Display cached authoritative state without submitting a command or a save.
        // The returned quote is only a confirmation preview, never purchase authority.
        public static ShopQuote FromSnapshot(ShopProduct product, ShopProductState item, ShopState state, string displayRevision)
        {
            if (product == null || item == null || state == null || string.IsNullOrEmpty(state.revision)) return null;
            return new ShopQuote { canExecute = state.ready && !state.needsRecovery && state.pendingResult == null && item.available && item.hasPrice,
                quoteId = state.revision + ":" + product.id, revision = displayRevision,
                currency = item.claimableRuby > 0 || item.useTicket ? ShopCurrency.Gold : product.priceCurrency,
                price = item.price, localizedPrice = item.localizedPrice,
                details = item.claimableRuby > 0 ? "해금된 루비 " + item.claimableRuby.ToString("N0") + "개 수령" :
                    item.useTicket ? "11회 이용권 1장 사용" : product.description };
        }
        public static bool Matches(ShopQuote server, ShopProductState item, long price, ShopCurrency currency, string localizedPrice,
            bool firstPurchase, long claimableRuby, bool useTicket) =>
            server?.canExecute == true && !string.IsNullOrEmpty(server.quoteId) && item != null &&
            server.price == price && server.currency == currency &&
            (currency != ShopCurrency.Cash || server.localizedPrice == localizedPrice) &&
            item.firstPurchase == firstPurchase && item.claimableRuby == claimableRuby && item.useTicket == useTicket;
    }
    public enum ShopResultKind { Purchase, Chest, Lottery }
    [Serializable] public sealed class ShopReward
    {
        public string name, grade, details, itemId, rewardType;
        public long quantity;
        public Sprite icon;
    }
    [Serializable] public sealed class ShopPurchaseResult
    {
        public bool success, needsRecovery, canInstantReveal;
        public string transactionId, productId, message;
        public ShopResultKind kind;
        public ShopReward[] rewards = Array.Empty<ShopReward>();
        public int lotteryRank;
        public long lotteryGold, purchaseGold;
        public bool lotteryPayoutPending, lotteryRevealed;
    }
    public sealed class ShopLotteryRevealResult
    {
        public bool success, newlyPaid;
        public string message;
        public ShopPurchaseResult result;
    }
    public sealed class ShopRecoveryResult
    {
        public bool resolved;
        public string message;
        public ShopPurchaseResult result;
    }
    public sealed class ShopVerificationResult
    {
        public bool success, cancelled;
        public string proofId, message;
    }
    // Google Play / AdMob adapters must recover using the same request ID.
    // Success returns an ID issued by the trusted server verifier, never a client completion flag.
    // Until configured, ordinary builds have no gateway; Editor OfflineShopOperations remains available.
    public abstract class ShopVerificationGateway : MonoBehaviour
    {
        public abstract bool Supports(ShopCurrency currency);
        public abstract void BeginOrRecover(string productId, string requestId, ShopCurrency currency, Action<ShopVerificationResult> done);
    }
    // Local lottery owns its deferred payout; other products retain server prices,
    // draws, guarantees, KST limits,
    // entitlements, ad verification and IAP receipts. Apply returned player data
    // and update Snapshot BEFORE completion. Never charge again during recovery.
    // Acknowledge only marks an already-issued result as seen; it never pays it.
    public abstract class ShopOperations : MonoBehaviour
    {
        public abstract ShopState Snapshot { get; }
        public event Action Changed;
        protected void NotifyChanged() => Changed?.Invoke();
        public virtual void RefreshState() { }
        public abstract void Preview(string productId, Action<ShopQuote> completion);
        public abstract void Execute(string productId, string quoteId, string requestId, Action<ShopPurchaseResult> completion);
        public virtual void ExecuteCurrency(string productId, string quoteId, string requestId, Action<ShopPurchaseResult> completion)
            => Execute(productId, quoteId, requestId, completion);
        public abstract void RecoverPending(string requestId, Action<ShopRecoveryResult> completion);
        public abstract void Acknowledge(string transactionId, Action<bool> completion);
        public virtual bool RequiresServerAcknowledgment(string transactionId) => true;
        // Legacy server receipts were already paid at purchase. Revealing them
        // must never grant again or replay a newly-paid success effect.
        public virtual void RevealLottery(string transactionId, Action<ShopLotteryRevealResult> completion)
        {
            var result = Snapshot?.pendingResult;
            bool valid = result?.success == true && result.kind == ShopResultKind.Lottery && result.transactionId == transactionId && !result.lotteryPayoutPending;
            if (valid) result.lotteryRevealed = true;
            completion?.Invoke(new ShopLotteryRevealResult { success = valid, result = valid ? result : null });
        }
    }

    // Keep one presentation while uncertain responses recover the original transaction.
    // A confirmed result/rejection ends it; elapsed time never completes a purchase.
    public sealed class CurrencyPurchaseFlow
    {
        private readonly string requestId;
        private float nextRecovery;
        private int recoveryFailures;
        private readonly Action<string, Action<ShopRecoveryResult>> recover;
        private Action<ShopPurchaseResult> complete;
        private bool waitingForRecovery, recoveryRequested;
        public bool IsPending => complete != null;

        public CurrencyPurchaseFlow(string requestId, float now,
            Action<string, Action<ShopRecoveryResult>> recover, Action<ShopPurchaseResult> complete)
        {
            this.requestId = requestId; nextRecovery = now;
            this.recover = recover; this.complete = complete;
        }
        public void Receive(ShopPurchaseResult result)
        {
            if (!IsPending) return;
            if (result == null || result.needsRecovery) { waitingForRecovery = true; return; }
            Finish(result);
        }
        public void Tick(float now, bool ready)
        {
            if (!IsPending) return;
            if (!ready || !waitingForRecovery || recoveryRequested || now < nextRecovery) return;
            recoveryRequested = true;
            bool delivered = false;
            void Retry() {
                recoveryRequested = false;
                nextRecovery = now + Mathf.Min(60f, 3f * Mathf.Pow(2, Mathf.Min(recoveryFailures++, 5)));
            }
            try { recover(requestId, result => {
                if (delivered || !IsPending) return; delivered = true;
                if (result?.resolved == true && result.result?.needsRecovery != true) {
                    Finish(result.result ?? new ShopPurchaseResult { message = result.message ?? "구매 기록을 확인했습니다." });
                } else Retry();
            }); }
            catch (Exception error) { Debug.LogException(error); if (!delivered && IsPending) Retry(); }
        }
        private void Finish(ShopPurchaseResult result)
        {
            var callback = complete; complete = null;
            callback?.Invoke(result);
        }
    }
}
