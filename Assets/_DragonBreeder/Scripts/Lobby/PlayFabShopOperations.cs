using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using DragonBreeder.Backend;
using PlayFab;
using UnityEngine;

namespace DragonBreeder.Lobby
{
    // Runtime component only. Saved scenes keep their authored shop and offline tests use their own provider.
    public sealed class PlayFabShopOperations : ShopOperations
    {
        [Serializable] private sealed class PendingPurchase
        {
            public string account, title, requestId, productId, quoteId, catalogVersion, proofId;
            public bool verificationPending;
            public bool currencyMessageOnly;
            public bool quotePending, firstPurchase, useTicket;
            public long displayedPrice, claimableRuby;
            public ShopCurrency displayedCurrency;
            public string displayedLocalizedPrice;
        }
        private ShopState state = new ShopState();
        private PendingPurchase pending;
        private string account, title, version, pendingPath;
        private bool busy, storageBlocked;
        private float retryAfter;
        private CurrencyPurchaseFlow currencyFlow;
        private bool keepCurrencyMessage;
        private int gold = -1, ruby = -1;
        private long stateKstDay = -1;
        private static long KstDay => (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 9 * 3600) / 86400;
        private LocalLottery lottery;
        private ShopVerificationGateway Gateway => GetComponent<ShopVerificationGateway>();
        private void ResolveRewardArt(ShopPurchaseResult result) {
            var icons = GetComponent<CharacterScreenController>()?.icons;
            var research = GetComponent<ResearchScreenController>()?.catalog;
            foreach (var reward in result?.rewards ?? Array.Empty<ShopReward>()) {
                if (reward == null) continue;
                if (reward.rewardType == "equipment") reward.icon = icons?.Equipment(reward.itemId);
                else if (reward.rewardType == "egg") reward.icon = icons?.EggFor(reward.grade);
                else if (reward.rewardType == "mineral") reward.icon = icons?.MineralFor(reward.grade);
                else if (reward.rewardType == "fragment") {
                    var entry = research?.entries?.FirstOrDefault(e => e.id == reward.itemId);
                    reward.icon = entry?.icon;
                    if (entry != null) reward.name = entry.displayName + " 조각";
                }
            }
        }
        private bool NeedsVerification(ShopProduct product) {
            var ps = state.products?.FirstOrDefault(p => p.productId == product.id);
            return (ps == null || ps.claimableRuby <= 0) && ps?.useTicket != true &&
                (product.priceCurrency == ShopCurrency.Cash || product.priceCurrency == ShopCurrency.Advertisement && ps?.adFree != true);
        }
        private void ApplyGatewayAvailability() {
            if (state.products == null || !ShopItemTable.TryLoad(out var table, out _)) return;
            foreach (var ps in state.products) {
                var product = table.products.FirstOrDefault(p => p.id == ps.productId);
                if (product != null && NeedsVerification(product) && (Gateway == null || !Gateway.Supports(product.priceCurrency))) {
                    ps.available = false;
                    ps.notice = product.priceCurrency == ShopCurrency.Cash ? "Google Play 결제 연결 준비 중" : "AdMob 연결 준비 중";
                }
            }
        }
        private readonly System.Random lotteryRandom = new System.Random();
        [Serializable] private sealed class LegacyShopDocument { public ShopPurchaseResult pendingResult; }
        private ShopPurchaseResult LegacyPending
        {
            get {
                if (state.pendingResult != null) return state.pendingResult;
                try { return Newtonsoft.Json.JsonConvert.DeserializeObject<LegacyShopDocument>(Service?.Data.DocumentJson("DB_Shop_v1") ?? "{}")?.pendingResult; }
                catch { state.needsRecovery = true; state.notice = "이전 상점 거래 기록을 확인할 수 없습니다."; return null; }
            }
        }
        public override ShopState Snapshot
        {
            get {
                if (lottery == null) return state;
                var local = lottery.Snapshot();
                bool localPage = GetComponent<ShopScreenController>()?.CurrentCategory == ShopCategory.Lottery;
                return new ShopState { ready = localPage ? local.ready : state.ready, needsRecovery = state.needsRecovery || local.needsRecovery || storageBlocked,
                    revision = state.revision + ":" + local.revision, catalogVersion = version,
                    notice = localPage ? local.notice ?? (Service.SupportsLocalLottery ? "" : "복권 기능을 준비 중입니다. 잠시 후 다시 이용해 주세요.") : state.notice,
                    pendingResult = LegacyPending ?? local.pendingResult,
                    products = (state.products ?? Array.Empty<ShopProductState>()).Where(p => !lottery.IsLottery(p.productId))
                        .Concat(local.products).ToArray() };
            }
        }
        private DragonBreederPlayerDataService Service => DragonBreederPlayerDataService.Instance;
        private static bool Offline
        {
            get {
#if UNITY_EDITOR
                return DragonBreeder.Testing.OfflineUiSession.Enabled;
#else
                return false;
#endif
            }
        }
        private void Update()
        {
            if (currencyFlow?.IsPending == true) {
                currencyFlow.Tick(Time.realtimeSinceStartup, !busy && Service?.IsReady == true);
                return;
            }
            // Retain the terminal Message until an explicit refresh/new purchase.
            // Keep background status refreshes from replacing the confirmed outcome.
            if (keepCurrencyMessage && stateKstDay == KstDay && account == Service?.Data.PlayFabId && title == PlayFabSettings.staticSettings.TitleId) return;
            if (Offline || busy || Time.unscaledTime < retryAfter || Service?.IsReady != true) return;
            // A failed first read or an operator enabling the shop must recover without
            // requiring a wallet change. Poll only while the authored shop is open.
            var shop = GetComponent<ShopScreenController>();
            // Local spending in another menu must not enqueue a shop read and
            // force that menu's unfinished draft to be saved. Real pending
            // purchases still recover with their original request ID.
            if (shop?.IsOpen != true && pending == null) return;
            bool retryVisible = !state.ready && shop?.IsOpen == true && shop.CurrentCategory != ShopCategory.Lottery && !storageBlocked;
            if (account != Service.Data.PlayFabId || title != PlayFabSettings.staticSettings.TitleId ||
                retryVisible || shop?.IsOpen == true && shop.CurrentCategory != ShopCategory.Lottery && stateKstDay != KstDay) RefreshState();
        }
        private bool Prepare()
        {
            if (Offline || Service?.IsReady != true || !PlayFabLoginService.IsLoggedIn) return false;
            if (!Service.RestoreShopCheckpoint()) { state.needsRecovery = true; state.notice = "상점 저장 복구를 확인해 주세요."; return false; }
            string nextAccount = Service.Data.PlayFabId, nextTitle = PlayFabSettings.staticSettings.TitleId;
            if (account == nextAccount && title == nextTitle && !string.IsNullOrEmpty(version)) return !storageBlocked;
            account = nextAccount; title = nextTitle; version = null; pendingPath = null;
            stateKstDay = -1; retryAfter = 0;
            pending = null; storageBlocked = false; state = new ShopState();
            lottery = null;
            if (!ShopItemTable.TryLoad(out var table, out string error))
            { state.notice = error; return false; }
            version = table.version;
            lottery = new LocalLottery(table.products, version,
                () => Service.Data.DocumentJson(LocalLottery.DocumentKey), () => Service.Data.Gold,
                () => Service.CanChangeLocalShop && Service.SupportsLocalLottery,
                (json, delta) => Service.ApplyLocalShopChanges(new[] { new DragonBreederDataChange { key = LocalLottery.DocumentKey, json = json } }, delta),
                () => lotteryRandom.NextDouble());
            using (var hash = SHA256.Create())
                pendingPath = Path.Combine(Application.persistentDataPath, "shop-pending-" +
                    BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(title + ":" + account))).Replace("-", "") + ".json");
            try {
                if (File.Exists(pendingPath)) {
                    pending = JsonUtility.FromJson<PendingPurchase>(File.ReadAllText(pendingPath, Encoding.UTF8));
                    if (pending == null || pending.account != account || pending.title != title || string.IsNullOrEmpty(pending.requestId))
                        throw new InvalidDataException("상점 복구 파일을 확인할 수 없습니다.");
                    var product = GetComponent<ShopScreenController>()?.catalog?.products?.FirstOrDefault(p => p.id == pending.productId);
                    if (product?.category == ShopCategory.Currency && product.rewardType == ShopRewardType.Currency)
                        pending.currencyMessageOnly = true;
                }
            } catch (Exception e) { storageBlocked = true; state.needsRecovery = true; state.notice = e.Message; return false; }
            return true;
        }
        private object Args(string productId = null, string quoteId = null, string requestId = null, string transactionId = null) =>
            new { productId, quoteId, requestId, transactionId, catalogVersion = version };
        private void Command(string handler, string id, object args, Action<DragonBreederCommandResult> done)
        {
            busy = true; string capturedAccount = account, capturedTitle = title;
            Service.ShopCommand(handler, id, args, result => {
                busy = false; retryAfter = Time.unscaledTime + 10;
                if (Service == null || Service.Data.PlayFabId != capturedAccount || PlayFabLoginService.PlayerId != capturedAccount ||
                    PlayFabSettings.staticSettings.TitleId != capturedTitle)
                { state = new ShopState(); done?.Invoke(new DragonBreederCommandResult { code = "ACCOUNT_CHANGED" }); return; }
                gold = Service.Data.Gold; ruby = Service.Data.Ruby;
                stateKstDay = KstDay;
                ResolveRewardArt(result?.shopResult);
                ResolveRewardArt(result?.shopState?.pendingResult);
                if (result?.shopState != null) { state = result.shopState; ApplyGatewayAvailability(); }
                else {
                    if (handler != "DB_ShopPurchase" || !Rejected(result?.code)) state.ready = false;
                    state.notice = FailureNotice(result);
                }
                done?.Invoke(result); NotifyChanged();
            });
        }
        public override void RefreshState()
        {
            if (busy) return;
            keepCurrencyMessage = false;
            if (!Prepare()) { NotifyChanged(); return; }
            if (pending != null)
            {
                if (Time.unscaledTime >= retryAfter) RecoverPending(pending.requestId, null);
                return;
            }
            if (GetComponent<ShopScreenController>()?.CurrentCategory == ShopCategory.Lottery)
            { gold = Service.Data.Gold; ruby = Service.Data.Ruby; NotifyChanged(); return; }
            if (Time.unscaledTime < retryAfter || state.ready && stateKstDay == KstDay)
            { NotifyChanged(); return; }
            Command("DB_ShopState", null, Args(), null);
        }
        private static string FailureNotice(DragonBreederCommandResult result)
        {
            if (result?.code == "CLOUDSCRIPT_ERROR")
                return "상점 서비스를 사용할 수 없습니다. 잠시 후 다시 시도해 주세요. [CLOUDSCRIPT_ERROR]";
            if (result?.code == "SHOP_NOT_READY") return "계정 데이터 저장·복구를 기다리고 있습니다.";
            if (result?.code == "NETWORK_ERROR") return "상점 서버 연결을 다시 시도합니다. [NETWORK_ERROR]";
            return (string.IsNullOrEmpty(result?.message) ? "상점 서버 응답을 확인할 수 없습니다." : result.message) +
                " [" + (string.IsNullOrEmpty(result?.code) ? "INVALID_SHOP_RESPONSE" : result.code) + "]";
        }
        public override void Preview(string productId, Action<ShopQuote> completion)
        {
            if (busy || !Prepare()) { completion?.Invoke(null); return; }
            if (lottery.IsLottery(productId)) {
                if (LegacyPending != null || pending != null || storageBlocked) { completion?.Invoke(null); return; }
                var quote = lottery.Preview(productId); quote.revision = Snapshot.revision;
                completion?.Invoke(quote); return;
            }
            if (!ShopItemTable.TryLoad(out var items, out _) || pending != null || LegacyPending != null || storageBlocked) { completion?.Invoke(null); return; }
            var product = items.products.FirstOrDefault(p => p.id == productId);
            var item = state.products?.FirstOrDefault(p => p.productId == productId);
            completion?.Invoke(ShopConfirmationQuote.FromSnapshot(product, item, state, Snapshot.revision));
        }
        public override void Execute(string productId, string quoteId, string requestId, Action<ShopPurchaseResult> completion)
            => ExecuteWithRecovery(productId, quoteId, requestId, completion, false);

        public override void ExecuteCurrency(string productId, string quoteId, string requestId, Action<ShopPurchaseResult> completion)
            => ExecuteWithRecovery(productId, quoteId, requestId, completion, true);

        private void ExecuteWithRecovery(string productId, string quoteId, string requestId, Action<ShopPurchaseResult> completion, bool currencyMessageOnly)
        {
            if (currencyFlow?.IsPending == true) {
                completion?.Invoke(new ShopPurchaseResult { message = "이전 구매 결과를 확인하고 있습니다." });
                return;
            }
            keepCurrencyMessage = false;
            string purchaseAccount = Service?.Data.PlayFabId, purchaseTitle = PlayFabSettings.staticSettings.TitleId;
            currencyFlow = new CurrencyPurchaseFlow(requestId, Time.realtimeSinceStartup, (id, done) => {
                if (purchaseAccount != Service?.Data.PlayFabId || purchaseAccount != PlayFabLoginService.PlayerId || purchaseTitle != PlayFabSettings.staticSettings.TitleId) {
                    done(new ShopRecoveryResult { resolved = true, result = new ShopPurchaseResult { message = "계정이 변경되었습니다. 기존 계정에서 거래를 확인해 주세요." } });
                    return;
                }
                RecoverPending(id, done);
            }, result => {
                keepCurrencyMessage = currencyMessageOnly && result != null && !result.needsRecovery;
                completion?.Invoke(result);
            });
            ExecuteCore(productId, quoteId, requestId, currencyFlow.Receive, currencyMessageOnly);
        }

        private void ExecuteCore(string productId, string quoteId, string requestId, Action<ShopPurchaseResult> completion, bool currencyMessageOnly)
        {
            if (busy || !Prepare() || pending != null) { completion?.Invoke(new ShopPurchaseResult { message = "이전 거래를 먼저 확인해 주세요." }); return; }
            if (lottery.IsLottery(productId)) {
                var result = LegacyPending != null || state.needsRecovery || storageBlocked ?
                    new ShopPurchaseResult { message = "이전 거래를 먼저 확인해 주세요." } : lottery.Execute(productId, quoteId, requestId);
                completion?.Invoke(result); NotifyChanged(); return;
            }
            if (!ShopItemTable.TryLoad(out var items, out _) || state.products?.FirstOrDefault(p => p.productId == productId) is not ShopProductState item) {
                completion?.Invoke(new ShopPurchaseResult { message = "상품 정보를 다시 확인해 주세요." }); return;
            }
            var product = items.products.First(p => p.id == productId);
            pending = new PendingPurchase { account = account, title = title, requestId = requestId, productId = productId, quoteId = quoteId, catalogVersion = version,
                currencyMessageOnly = currencyMessageOnly, quotePending = true,
                displayedPrice = item.price, displayedCurrency = item.claimableRuby > 0 || item.useTicket ? ShopCurrency.Gold : product.priceCurrency,
                displayedLocalizedPrice = item.localizedPrice, firstPurchase = item.firstPurchase, claimableRuby = item.claimableRuby, useTicket = item.useTicket,
                verificationPending = NeedsVerification(product) };
            try {
                // Persist the exact retry payload before sending any charge.
                PersistPending();
            } catch (Exception e) { pending = null; completion?.Invoke(new ShopPurchaseResult { message = "거래 복구 정보를 저장할 수 없습니다: " + e.Message }); return; }
            if (pending.verificationPending) AcquireProof(completion);
            else SubmitConfirmedPurchase(completion);
        }
        private void PersistPending() {
            string temp = pendingPath + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) {
                var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(pending)); stream.Write(bytes, 0, bytes.Length); stream.Flush(true);
            }
            if (File.Exists(pendingPath)) File.Replace(temp, pendingPath, null); else File.Move(temp, pendingPath);
        }
        private void AcquireProof(Action<ShopPurchaseResult> completion) {
            if (Gateway == null || !ShopItemTable.TryLoad(out var items, out _)) {
                completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = "결제/광고 서비스 연결 후 기존 거래를 확인해 주세요." }); return;
            }
            var original = pending;
            var product = items.products.First(p => p.id == original.productId);
            busy = true; bool delivered = false;
            try { Gateway.BeginOrRecover(product.id, original.requestId, product.priceCurrency, result => {
                if (delivered) return; delivered = true;
                busy = false;
                if (pending != original || Service.Data.PlayFabId != original.account || PlayFabLoginService.PlayerId != original.account || PlayFabSettings.staticSettings.TitleId != original.title) {
                    completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = "계정이 변경되었습니다." }); return;
                }
                if (result?.cancelled == true) { ClearPending(); completion?.Invoke(new ShopPurchaseResult { message = result.message ?? "취소되었습니다." }); return; }
                if (result?.success != true || string.IsNullOrEmpty(result.proofId)) {
                    completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = result?.message ?? "결제/광고 확인을 기다리고 있습니다." }); return;
                }
                pending.proofId = result.proofId; pending.verificationPending = false;
                try { PersistPending(); } catch (Exception e) { storageBlocked = true; completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = e.Message }); return; }
                SubmitConfirmedPurchase(completion);
            }); }
            catch (Exception e) {
                if (delivered) return; delivered = true; busy = false;
                Debug.LogException(e, this);
                completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = "기존 결제/광고 거래를 다시 확인해 주세요." });
            }
        }
        private void SubmitConfirmedPurchase(Action<ShopPurchaseResult> completion) {
            // Called only after final confirmation (or recovery of that confirmed intent).
            // Necessary economy saves and the authoritative quote happen inside processing.
            var original = pending;
            Command("DB_ShopPreview", null, Args(productId: original.productId), response => {
                if (pending != original || response?.code == "ACCOUNT_CHANGED") {
                    completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = "계정이 변경되었습니다. 기존 구매 상태를 확인해 주세요." }); return;
                }
                var item = response?.shopState?.products?.FirstOrDefault(p => p.productId == original.productId);
                bool matches = pending == original && response?.ok == true && ShopConfirmationQuote.Matches(response.shopQuote, item,
                    original.displayedPrice, original.displayedCurrency, original.displayedLocalizedPrice, original.firstPurchase, original.claimableRuby, original.useTicket);
                if (!matches) {
                    bool verified = !string.IsNullOrEmpty(original.proofId);
                    if (!verified && pending == original) ClearPending();
                    completion?.Invoke(new ShopPurchaseResult { needsRecovery = verified, message = verified ?
                        "검증된 결제/광고의 지급을 확인해 주세요." : "상품 정보 또는 구매 조건을 확인하지 못했습니다. 다시 선택해 주세요." }); return;
                }
                pending.quoteId = response.shopQuote.quoteId;
                pending.quotePending = false;
                try { PersistPending(); }
                catch (Exception e) { storageBlocked = true; completion?.Invoke(new ShopPurchaseResult { needsRecovery = true, message = e.Message }); return; }
                SendPurchase(completion);
            });
        }
        private static bool Rejected(string code)
            => DragonBreederPlayerDataService.IsDefinitiveShopRejection(code);
        private void ClearPending()
        {
            try { if (File.Exists(pendingPath)) File.Delete(pendingPath); pending = null; }
            catch (Exception e) { storageBlocked = true; state.needsRecovery = true; state.notice = "거래 복구 정보 정리 실패: " + e.Message; }
        }
        private void SendPurchase(Action<ShopPurchaseResult> completion)
        {
            var payload = pending;
            Command("DB_ShopPurchase", payload.requestId, payload, r => {
                if (r?.ok == true) {
                    if (r.shopResult == null) ClearPending();
                    completion?.Invoke(r.shopResult ?? new ShopPurchaseResult { message = "이미 확인한 거래입니다." });
                } else {
                    bool uncertain = r?.code != "ACCOUNT_CHANGED" && (!Rejected(r?.code) || !string.IsNullOrEmpty(payload.proofId));
                    if (!uncertain && r?.code != "ACCOUNT_CHANGED") ClearPending();
                    if (uncertain) state.needsRecovery = true;
                    completion?.Invoke(new ShopPurchaseResult { needsRecovery = uncertain, message = r?.message ?? "거래 상태를 확인해 주세요." });
                }
            });
        }
        public override void RecoverPending(string requestId, Action<ShopRecoveryResult> completion)
        {
            if (busy || !Prepare()) { completion?.Invoke(new ShopRecoveryResult()); return; }
            if (pending == null && LegacyPending == null &&
                (GetComponent<ShopScreenController>()?.CurrentCategory == ShopCategory.Lottery || lottery.Owns(requestId)))
            { completion?.Invoke(lottery.Recover()); NotifyChanged(); return; }
            if (pending?.verificationPending == true) {
                AcquireProof(result => completion?.Invoke(new ShopRecoveryResult { resolved = !result.needsRecovery, result = result.success ? result : null, message = result.message })); return;
            }
            if (pending?.quotePending == true) {
                SubmitConfirmedPurchase(result => completion?.Invoke(new ShopRecoveryResult { resolved = !result.needsRecovery, result = result, message = result.message })); return;
            }
            string id = pending?.requestId ?? requestId;
            Command("DB_ShopRecover", id, Args(requestId: id), r => CompleteRecovery(r, completion));
        }
        private void CompleteRecovery(DragonBreederCommandResult r, Action<ShopRecoveryResult> completion)
        {
            if (r?.ok == true && pending != null && !r.shopRequestFound) {
                if (!string.IsNullOrEmpty(pending.proofId)) {
                    SendPurchase(result => completion?.Invoke(new ShopRecoveryResult { resolved = !result.needsRecovery, result = result.success ? result : null, message = result.message }));
                    return;
                }
                if (pending.currencyMessageOnly) {
                    ClearPending();
                    state.needsRecovery = storageBlocked;
                    var failure = new ShopPurchaseResult { message = "구매가 처리되지 않았습니다." };
                    completion?.Invoke(new ShopRecoveryResult { resolved = true, result = failure, message = failure.message });
                    return;
                }
                // Recovery did not find a prepared transaction. Retry only its original payload.
                SendPurchase(result => completion?.Invoke(new ShopRecoveryResult { resolved = !result.needsRecovery, result = result.success ? result : null, message = result.message }));
                return;
            }
            if (r?.ok == true && r.shopResult == null) ClearPending();
            completion?.Invoke(new ShopRecoveryResult { resolved = r?.ok == true, result = r?.shopResult, message = r?.message });
        }
        public override void Acknowledge(string transactionId, Action<bool> completion)
        {
            if (busy || !Prepare()) { completion?.Invoke(false); return; }
            if (lottery.Owns(transactionId)) {
                // The ledger/checkpoint is durable locally. Upload at shop close/menu
                // transitions, or before the next authoritative Ruby/cash purchase.
                bool ok = lottery.Acknowledge(transactionId);
                completion?.Invoke(ok); NotifyChanged();
                return;
            }
            Command("DB_ShopAcknowledge", "ack_" + transactionId, Args(transactionId: transactionId), r => {
                if (r?.ok == true) ClearPending();
                completion?.Invoke(r?.ok == true);
            });
        }
        public override bool RequiresServerAcknowledgment(string transactionId) => lottery?.Owns(transactionId) != true;
        public override void RevealLottery(string transactionId, Action<ShopLotteryRevealResult> completion)
        {
            if (busy || !Prepare()) { completion?.Invoke(new ShopLotteryRevealResult { message = "잠시 후 다시 확인해 주세요." }); return; }
            if (lottery.Owns(transactionId)) { var result = lottery.Reveal(transactionId); completion?.Invoke(result); NotifyChanged(); return; }
            base.RevealLottery(transactionId, completion);
        }
    }
}
