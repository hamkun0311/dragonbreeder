const assert = require('node:assert/strict');
const fs = require('fs');
const path = require('path');
const source = fs.readFileSync(path.join(__dirname, 'shop-complete.test.js'), 'utf8').replace(/\r\n/g,'\n').split('\nlet count = 0;')[0];
const makeBase = new Function('require', '__dirname', source + '\nreturn make;')(require, __dirname);
const measurements = [];
function make() {
    const h = makeBase();
    let issued = [], total = 0;
    // A conservative test budget, not a claim about every title's configured limit.
    h.apiBudget = 25;
    for (const name of Object.keys(h.context.server)) {
        const original = h.context.server[name];
        h.context.server[name] = function (...args) {
            issued.push(name);
            if (++total > h.apiBudget) throw Error('API_CALL_BUDGET_EXCEEDED');
            return original(...args);
        };
    }
    const call = h.call;
    h.call = (handler, args) => {
        issued = []; total = 0;
        const result = call(handler, args);
        const methods = {};
        for (const name of issued) methods[name] = (methods[name] || 0) + 1;
        measurements.push({ handler, productId: args?.productId, ok: result.ok, calls: total, methods });
        assert.equal(h.context.dbShopRequestContext, null, handler + ' retained invocation data');
        return result;
    };
    return h;
}
let checks = 0;
function test(name, fn) { fn(); checks++; console.log('PASS ' + name); }
test('state, preview, every product purchase and acknowledgment fit the invocation budget', () => {
    const catalog = make().context.DB_SHOP_TABLE.products;
    for (const p of catalog) {
        const h = make();
        assert.equal(h.call('DB_ShopState', h.args()).ok, true);
        const result = p.priceCurrency >= 2 ? h.buyVerified(p.id) : h.buy(p.id);
        assert.equal(result.ok, true, p.id + ': ' + JSON.stringify(result));
        assert.equal(h.ack(result.shopResult.transactionId).ok, true, p.id);
    }
});
test('reply contains committed balances and ownership, not the quote snapshot', () => {
    const h = make();
    const r = h.buy('gold_5000'); assert.equal(r.ok, true);
    assert.deepEqual(JSON.parse(JSON.stringify(r.balances)), [{ code:'GD',value:105000 },{ code:'RB',value:980 }]);
    assert.equal(r.shopState.products.find(p=>p.productId==='gold_5000').purchased, true);
    assert.equal(r.shopState.pendingResult.transactionId, r.shopResult.transactionId);
    assert.equal(r.shopState.needsRecovery, false);
    assert.ok(r.shopState.revision.includes(':105000:980:'));
});
test('configuration, currencies and player data are read again on the next invocation', () => {
    const h = make();
    assert.equal(h.call('DB_ShopState', h.args()).shopState.ready, true);
    h.state.title.DB_ShopRuntime_v1 = '{"enabled":false}';
    assert.equal(h.call('DB_ShopState', h.args()).shopState.ready, false);
    h.state.title.DB_ShopRuntime_v1 = '{"enabled":true}'; h.state.currency.GD = 123;
    assert.ok(h.call('DB_ShopState', h.args()).shopState.revision.includes(':123:1000:'));
    h.context.currentPlayerId = 'ANOTHER_PLAYER';
    h.state.readOnly.DB_Shop_v1 = JSON.stringify({schemaVersion:1,revision:9,pendingResult:null});
    assert.ok(h.call('DB_ShopState',h.args()).shopState.revision.includes(':9:123:1000:'));
});
test('lost reply after commit recovers the same ID without a second debit or grant', () => {
    const h = make();
    const read = h.context.server.GetUserReadOnlyData; let injected = false;
    h.context.server.GetUserReadOnlyData = request => {
        if (!injected && h.state.internal.DB_ShopReceipt_purchase_request_0001 &&
            JSON.parse(h.state.internal.DB_Transaction_v1).pending === null) {
            injected = true; throw Error('SIMULATED_REPLY_READ_LOSS');
        }
        return read(request);
    };
    assert.equal(h.buy('gold_5000').ok, false);
    assert.equal(h.state.currency.GD,105000); assert.equal(h.state.currency.RB,980);
    const calls = h.state.currencyCalls;
    for (let i=0;i<2;i++) {
        const r=h.call('DB_ShopRecover',h.args({requestId:'purchase_request_0001'}));
        assert.equal(r.ok,true);assert.equal(r.shopResult.productId,'gold_5000');
        assert.equal(h.state.currencyCalls,calls);
    }
});
test('partial debit recovery and a maximum-length eleven-draw request fit the budget', () => {
    const h = make(); h.state.failAfterCurrencyWrite = true;
    assert.equal(h.buy('gold_5000').ok,false);
    assert.equal(h.call('DB_ShopRecover',h.args({requestId:'purchase_request_0001'})).ok,true);
    assert.equal(h.state.currencyCalls,2);
    const chest = make(); chest.context.Math=Object.create(Math); chest.context.Math.random=()=>0;
    const r=chest.buy('chest_eleven','r'.repeat(80)); assert.equal(r.ok,true,JSON.stringify(r));
    assert.equal(r.shopResult.rewards.length,11);
});
test('one configuration request per successful shop invocation', () => {
    for (const row of measurements.filter(r=>r.ok)) {
        assert.ok((row.methods.GetTitleData||0)<=1, JSON.stringify(row));
        assert.ok(row.calls<=25, JSON.stringify(row));
    }
});
const totals = {};
for (const row of measurements.filter(r=>r.ok)) totals[row.handler]=Math.max(totals[row.handler]||0,row.calls);
const output=path.join(__dirname,'../../Docs/ShopMenu/20261110_ApiBudget');
fs.mkdirSync(output,{recursive:true});
fs.writeFileSync(path.join(output,'api-budget-validation.json'),JSON.stringify({passed:true,checks,testBudget:25,maxCalls:totals,measurements},null,2));
console.log(checks+' API budget checks passed; max calls '+JSON.stringify(totals));
