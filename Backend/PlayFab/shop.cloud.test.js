const assert = require('assert');
const fs = require('fs');
const path = require('path');
const vm = require('vm');
// Reuse the existing API/failure simulator without executing its test cases.
const harnessModule = { exports: {} };
vm.runInNewContext(fs.readFileSync(path.join(__dirname, 'dragonbreeder.cloud.test.js'), 'utf8').split('const harness = createHarness();')[0] + '\nmodule.exports = createHarness;',
    { require, __dirname, module: harnessModule });
function make() {
    const h = harnessModule.exports();
    h.state.currency = { GD: 100000, RB: 1000 };
    h.state.readOnly.DB_Profile_v1 = JSON.stringify({ schemaVersion: 1 });
    h.state.title.DB_ShopRuntime_v1 = JSON.stringify({ enabled: true });
    h.context.DB_SHOP_TABLE = JSON.parse(fs.readFileSync(path.join(__dirname, 'shop-items.generated.json'), 'utf8'));
    vm.runInContext(fs.readFileSync(path.join(__dirname, 'shop.cloud.js'), 'utf8'), h.context);
    h.version = h.context.DB_SHOP_TABLE.version;
    h.args = extra => ({ catalogVersion: h.version, ...extra });
    h.quote = id => h.call('DB_ShopPreview', h.args({ productId: id })).shopQuote;
    h.buy = (id, requestId = 'purchase_request_0001') => h.call('DB_ShopPurchase', h.args({ productId: id, requestId, quoteId: h.quote(id).quoteId }));
    return h;
}
let count = 0;
function test(name, fn) { fn(); count++; console.log('PASS ' + name); }
test('seven approved currency products only', () => {
    const h = make(), s = h.call('DB_ShopState', h.args()).shopState;
    assert.equal(s.products.filter(p => p.available).length, 7);
    for (const p of s.products.filter(p => p.available)) {
        const x = make(), product = x.context.DB_SHOP_TABLE.products.find(v => v.id === p.productId);
        const r = x.buy(p.productId);
        assert.equal(r.ok, true); assert.equal(r.shopResult.success, true);
        assert.equal(x.state.currency.RB, 1000 - (product.priceCurrency === 1 ? product.referencePrice : 0));
        assert.equal(x.state.currency.GD, 100000 - (product.priceCurrency === 0 ? product.referencePrice : 0) +
            (product.rewardType === 1 ? r.shopResult.lotteryGold : product.rewardGold));
    }
});
test('disabled until operator enables and matching CSV required', () => {
    const h = make(); delete h.state.title.DB_ShopRuntime_v1;
    assert.equal(h.call('DB_ShopState', h.args()).shopState.ready, false);
    assert.equal(h.buy('gold_5000').ok, false);
    h.state.title.DB_ShopRuntime_v1 = '{"enabled":true}';
    assert.equal(h.call('DB_ShopState', { catalogVersion: 'old' }).shopState.ready, false);
});
test('no fake ads, IAP or incomplete chest rewards', () => {
    for (const id of ['chest_daily', 'chest_one', 'chest_eleven', 'gold_ad', 'ruby_80', 'starter']) {
        const h = make(); assert.equal(h.buy(id).ok, false); assert.equal(h.state.currencyCalls, 0);
    }
});
test('server price and quote replace client supplied amounts', () => {
    const h = make(); const r = h.call('DB_ShopPurchase', h.args({ productId: 'gold_5000', quoteId: h.quote('gold_5000').quoteId,
        requestId: 'purchase_request_0001', price: 0, rewardGold: 999999 }));
    assert.equal(r.ok, true); assert.equal(h.state.currency.RB, 980); assert.equal(h.state.currency.GD, 105000);
});
test('stale quote, insufficient funds and cap reject before any mutation', () => {
    const h = make(), q = h.quote('gold_5000'); h.state.currency.GD++;
    assert.equal(h.call('DB_ShopPurchase', h.args({ productId: 'gold_5000', quoteId: q.quoteId, requestId: 'purchase_request_0001' })).code, 'SHOP_QUOTE_EXPIRED');
    h.state.currency.RB = 1; assert.equal(h.buy('gold_5000').code, 'INSUFFICIENT_CURRENCY');
    h.state.currency.RB = 1000; h.state.currency.GD = 2147483647;
    assert.equal(h.buy('gold_5000').code, 'CURRENCY_OUT_OF_RANGE'); assert.equal(h.state.currencyCalls, 0);
});
test('lost debit response recovers both currencies exactly once', () => {
    const h = make(); h.state.failAfterCurrencyWrite = true;
    assert.equal(h.buy('gold_5000').ok, false); assert.equal(h.state.currency.RB, 980);
    const r = h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' }));
    assert.equal(r.ok, true); assert.equal(r.shopResult.success, true);
    assert.equal(h.state.currency.GD, 105000); assert.equal(h.state.currencyCalls, 2);
    h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' })); assert.equal(h.state.currencyCalls, 2);
});
test('document failure does not repeat either currency step', () => {
    const h = make(); h.state.failNextReadOnlyWrite = true;
    assert.equal(h.buy('gold_5000').ok, false); assert.equal(h.state.currencyCalls, 2);
    assert.equal(h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' })).ok, true);
    assert.equal(h.state.currencyCalls, 2);
});
test('durable receipt survives rolling journal cache and payload conflicts', () => {
    const h = make(), q = h.quote('gold_5000'); h.buy('gold_5000');
    const j = JSON.parse(h.state.internal.DB_Transaction_v1); j.recent = []; h.state.internal.DB_Transaction_v1 = JSON.stringify(j);
    assert.equal(h.call('DB_ShopPurchase', h.args({ productId: 'gold_5000', quoteId: q.quoteId, requestId: 'purchase_request_0001' })).ok, true);
    assert.equal(h.state.currencyCalls, 2);
    assert.equal(h.call('DB_ShopPurchase', h.args({ productId: 'gold_15000', quoteId: q.quoteId, requestId: 'purchase_request_0001' })).code, 'REQUEST_ID_CONFLICT');
});
test('acknowledgment clears presentation, never rewards', () => {
    const h = make(); h.buy('gold_5000'); assert.equal(h.buy('gold_15000', 'purchase_request_0002').ok, false);
    for (let i = 0; i < 2; i++) assert.equal(h.call('DB_ShopAcknowledge', h.args({ transactionId: 'purchase_request_0001' })).ok, true);
    assert.equal(h.state.currencyCalls, 2);
    const r = h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' }));
    assert.equal(r.shopResult, null); assert.equal(r.shopState.pendingResult, null); assert.equal(r.shopRequestFound, true);
});
test('lottery probabilities boundaries, prize hidden until client scratch', () => {
    for (const [random, rank] of [[0,1],[0.00999,1],[0.01,2],[0.05999,2],[0.06,3],[0.35999,3],[0.36,4],[0.99999,4]]) {
        const h = make(); h.context.Math = Object.create(Math); h.context.Math.random = () => random;
        const r = h.buy('lottery_bronze'); assert.equal(r.shopResult.lotteryRank, rank);
        assert.equal(r.shopResult.canInstantReveal, false);
    }
});
test('receipt storage failure and final journal failure are recoverable', () => {
    for (const stage of ['receipt', 'final']) {
        const h = make(), update = h.context.server.UpdateUserInternalData;
        let injected = false;
        h.context.server.UpdateUserInternalData = request => {
            const receipt = Object.keys(request.Data).some(k => k.startsWith('DB_ShopReceipt_'));
            const final = request.Data.DB_Transaction_v1 && !JSON.parse(request.Data.DB_Transaction_v1).pending;
            if (!injected && (stage === 'receipt' ? receipt : final)) { injected = true; throw Error('SIMULATED_INTERNAL_WRITE_FAILURE'); }
            return update(request);
        };
        assert.equal(h.buy('gold_5000').ok, false); assert.equal(injected, true);
        const r = h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' }));
        assert.equal(r.ok, true); assert.equal(r.shopResult.success, true); assert.equal(h.state.currencyCalls, 2);
    }
});
test('acknowledgment interruption resumes without resurrecting reward', () => {
    const h = make(); h.buy('gold_5000'); h.state.failNextReadOnlyWrite = true;
    assert.equal(h.call('DB_ShopAcknowledge', h.args({ transactionId: 'purchase_request_0001' })).ok, false);
    const r = h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' }));
    assert.equal(r.ok, true); assert.equal(r.shopResult, null); assert.equal(h.state.currencyCalls, 2);
});
test('unknown recovery and a new login recover server unseen results', () => {
    const h = make(); const empty = h.call('DB_ShopRecover', h.args({ requestId: 'never_sent_request' }));
    assert.equal(empty.shopRequestFound, false); assert.equal(empty.shopResult, null); assert.equal(h.state.currencyCalls, 0);
    h.context.Math = Object.create(Math); h.context.Math.random = () => 0.99;
    h.buy('lottery_silver'); const r = h.call('DB_ShopState', h.args());
    assert.equal(r.shopState.pendingResult.transactionId, 'purchase_request_0001'); assert.equal(h.state.currencyCalls, 1);
});
test('break-even lottery still stores one receipt without currency API mutation', () => {
    const h = make(); h.context.Math = Object.create(Math); h.context.Math.random = () => 0.1;
    h.context.DB_SHOP_TABLE.products.find(p => p.id === 'lottery_silver').lotteryGold[2] = 3000; // controlled break-even fixture
    const r = h.buy('lottery_silver'); assert.equal(r.ok, true); assert.equal(r.shopResult.lotteryGold, 3000);
    assert.equal(h.state.currency.GD, 100000); assert.equal(h.state.currencyCalls, 0);
    assert.equal(h.call('DB_ShopRecover', h.args({ requestId: 'purchase_request_0001' })).shopResult.lotteryRank, 3);
});
test('local commit cannot forge shop state', () => {
    const h = make(); const r = h.call('DB_CommitLocalState', { requestId: 'forge_shop_state_001', expectedGold: 100000,
        gold: 100000, documents: [{ key: 'DB_Shop_v1', before: null, json: '{"revision":0}' }] });
    assert.equal(r.ok, false); assert.equal(h.state.readOnly.DB_Shop_v1, undefined);
});
console.log(`${count} shop server checks passed`);
