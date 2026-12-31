const assert = require('node:assert/strict');
const fs = require('fs');
const vm = require('vm');
const source = fs.readFileSync(__dirname + '/shop.cloud.test.js', 'utf8').split('let count = 0;')[0];
const makeBase = new Function('require', '__dirname', source + '\nreturn make;')(require, __dirname);
function make() {
    const h = makeBase();
    h.context.DB_SHOP_REWARD_RULES = { initialOptionByGrade: { D:1,C:1,B:1,A:1,S:1 }, mineralQuantity:10, scrollFragmentQuantity:10 };
    h.state.title.DB_ShopRuntime_v1 = JSON.stringify({ enabled:true, googlePlayVerifiedPurchases:true, adMobVerifiedRewards:true });
    h.clock = Date.UTC(2026,10,10,14,59,0);
    h.context.Date = class extends Date { static now() { return h.clock; } };
    let seq = 0;
    h.buyVerified = (id, proofId = 'verified_proof_' + (++seq), requestId = 'verified_purchase_' + seq) => {
        h.state.internal['DB_ShopProof_' + proofId] = JSON.stringify({ schemaVersion:1, playerId:h.context.currentPlayerId, requestId,
            productId:id, kind:id.endsWith('_ad') || id === 'chest_daily' ? 'admob' : 'google_play', expiresAtUtcMs:h.clock + 3600000 });
        return h.call('DB_ShopPurchase', h.args({ productId:id, requestId, proofId, quoteId:h.quote(id).quoteId }));
    };
    h.ack = id => h.call('DB_ShopAcknowledge', h.args({ transactionId:id }));
    h.account = () => JSON.parse(h.state.readOnly.DB_ShopAccount_v1);
    return h;
}
let count = 0;
function test(name, run) { run(); count++; console.log('PASS ' + name); }
test('all nineteen products supported only with configured verification and reward data', () => {
    const h = make();
    assert.equal(h.call('DB_ShopState', h.args()).shopState.products.filter(p => p.available).length, 19);
    for (const product of h.context.DB_SHOP_TABLE.products) {
        const x=make();
        const r=product.priceCurrency>=2 ? x.buyVerified(product.id) : x.buy(product.id);
        assert.equal(r.ok,true,product.id+': '+JSON.stringify(r));
        assert.equal(r.shopResult.success,true,product.id);
        assert.equal(x.ack(r.shopResult.transactionId).ok,true,product.id+' acknowledgment');
    }
    h.state.title.DB_ShopRuntime_v1 = '{"enabled":true}';
    assert.equal(h.call('DB_ShopState', h.args()).shopState.products.filter(p => p.available).length, 9);
});
test('Google Play first purchase double is per product and replay-safe', () => {
    const h = make();
    let r = h.buyVerified('ruby_80'); assert.equal(r.ok,true); assert.equal(h.state.currency.RB,1160);
    assert.equal(h.ack(r.shopResult.transactionId).ok,true);
    r = h.buyVerified('ruby_80'); assert.equal(r.ok,true); assert.equal(h.state.currency.RB,1240);
    assert.equal(h.ack(r.shopResult.transactionId).ok,true);
    r = h.buyVerified('ruby_250'); assert.equal(r.ok,true); assert.equal(h.state.currency.RB,1740);
});
test('unverified, wrong-account, expired and reused proofs never award', () => {
    const h = make();
    assert.equal(h.buy('ruby_80').code, 'SHOP_VERIFICATION_REQUIRED');
    h.buyVerified('ruby_80','proof_original','purchase_original'); h.ack('purchase_original');
    let args = h.args({ productId:'ruby_80', requestId:'purchase_replay_2', proofId:'proof_original', quoteId:h.quote('ruby_80').quoteId });
    assert.equal(h.call('DB_ShopPurchase',args).code,'SHOP_VERIFICATION_REQUIRED');
    for (const change of [{ playerId:'another-player' },{ expiresAtUtcMs: h.clock - 1 },{ productId:'ruby_500' }, {kind:'client_sdk_success'}]) {
        const proof = JSON.parse(h.state.internal.DB_ShopProof_proof_original);
        delete proof.consumedBy; Object.assign(proof,change);
        h.state.internal.DB_ShopProof_proof_invalid = JSON.stringify(proof);
        args.proofId = 'proof_invalid';
        assert.equal(h.call('DB_ShopPurchase',args).code,'SHOP_VERIFICATION_REQUIRED');
    }
    assert.equal(h.state.currency.RB,1160);
});
test('AdMob limits are independent, KST reset, cancellation has no writes', () => {
    const h = make();
    assert.equal(h.buy('gold_ad').code,'SHOP_VERIFICATION_REQUIRED');
    assert.equal(h.state.currencyCalls,0);
    for (let i=0;i<3;i++) { const r=h.buyVerified('gold_ad'); assert.equal(r.ok,true); h.ack(r.shopResult.transactionId); }
    assert.equal(h.buyVerified('gold_ad').code,'SHOP_UNAVAILABLE');
    assert.equal(h.buyVerified('ruby_ad').ok,true); h.ack('verified_purchase_5');
    h.clock += 60000;
    assert.equal(h.buyVerified('gold_ad').ok,true);
});
test('starter grants one ticket; ticket replaces ruby payment and is consumed once', () => {
    const h=make(); const r=h.buyVerified('starter'); assert.equal(r.ok,true);
    assert.equal(h.account().tickets,1); assert.equal(h.state.currency.GD,110000); assert.equal(h.state.currency.RB,1300);
    h.ack(r.shopResult.transactionId);
    assert.equal(h.buyVerified('starter').code,'SHOP_UNAVAILABLE');
    const q=h.quote('chest_eleven'); assert.equal(q.price,0);
    const args=h.args({ productId:'chest_eleven',quoteId:q.quoteId,requestId:'ticket_draw_0001' });
    const chest=h.call('DB_ShopPurchase',args); assert.equal(chest.ok,true); assert.equal(chest.shopResult.rewards.length,11);
    assert.ok(chest.shopResult.rewards.some(r=>r.grade==='A'||r.grade==='S'));
    assert.equal(h.account().tickets,0); assert.equal(h.state.currency.RB,1300);
    assert.equal(h.call('DB_ShopPurchase',args).ok,true); assert.equal(h.account().tickets,0);
});
test('all chest categories write actual inventory; bundles are ten including S', () => {
    for (const [random,type] of [[0,'equipment'],[.4,'egg'],[.6,'mineral'],[.9,'fragment']]) {
        const h=make(); let index=0;
        h.context.Math=Object.create(Math); h.context.Math.random=()=>index++%3===0?.9999:random;
        const r=h.buy('chest_one'); assert.equal(r.ok,true,JSON.stringify(r));
        const reward=r.shopResult.rewards[0]; assert.equal(reward.rewardType,type); assert.equal(reward.grade,'S');
        assert.equal(reward.quantity,type==='mineral'||type==='fragment'?10:1);
        if(type==='equipment') {
            const page=JSON.parse(h.state.readOnly.DB_Equipment_000); assert.equal(page.items[0].options.length,1);
            assert.equal(page.items[0].options[0].value,'1'); assert.equal(page.items[0].enhancementLevel,'0');
        } else assert.ok(h.state.readOnly.DB_Resources_v1);
    }
});
test('ruby pass unlocks purchase day, rejects active repurchase, preserves expired unclaimed rewards', () => {
    const h=make(); let r=h.buyVerified('ruby_pass'); assert.equal(r.ok,true); h.ack(r.shopResult.transactionId);
    assert.equal(h.quote('ruby_pass').price,0);
    r=h.buy('ruby_pass','pass_claim_0001'); assert.equal(r.ok,true); assert.equal(h.state.currency.RB,1320); h.ack('pass_claim_0001');
    assert.equal(h.buyVerified('ruby_pass').code,'SHOP_UNAVAILABLE');
    h.clock+=35*86400000;
    assert.equal(h.quote('ruby_pass').price,0);
    r=h.buy('ruby_pass','pass_claim_0002'); assert.equal(r.ok,true); assert.equal(h.state.currency.RB,1900); h.ack('pass_claim_0002');
    assert.equal(h.buyVerified('ruby_pass').ok,true);
});
test('ad removal bypasses proof while preserving independent limits', () => {
    const h=make(); const r=h.buyVerified('ad_removal'); assert.equal(r.ok,true); h.ack(r.shopResult.transactionId);
    assert.equal(h.buyVerified('ad_removal').code,'SHOP_UNAVAILABLE');
    h.state.title.DB_ShopRuntime_v1='{"enabled":true}';
    for(let i=0;i<3;i++){ const r=h.buy('ruby_ad','ad_free_claim_00'+i); assert.equal(r.ok,true); h.ack(r.shopResult.transactionId); }
    assert.equal(h.buy('ruby_ad','ad_free_claim_004').code,'SHOP_UNAVAILABLE');
});
test('verified purchase recovers partial currency/proof/receipt writes without duplicate benefit', () => {
    for(const stage of ['currency','proof','receipt','document']) {
        const h=make(); let injected=false;
        if(stage==='currency')h.state.failAfterCurrencyWrite=true;
        if(stage==='document')h.state.failNextReadOnlyWrite=true;
        const update=h.context.server.UpdateUserInternalData;
        if(stage==='proof'||stage==='receipt') h.context.server.UpdateUserInternalData=req=>{
            if(!injected&&Object.keys(req.Data).some(k=>k.startsWith(stage==='proof'?'DB_ShopProof_':'DB_ShopReceipt_'))){injected=true;throw Error('SIMULATED_WRITE_FAILURE');}
            return update(req);
        };
        assert.equal(h.buyVerified('starter','proof_recover_01','purchase_recover_01').ok,false);
        const r=h.call('DB_ShopRecover',h.args({requestId:'purchase_recover_01'})); assert.equal(r.ok,true,stage);
        assert.equal(h.state.currency.GD,110000);assert.equal(h.state.currency.RB,1300);assert.equal(h.account().tickets,1);
        assert.equal(JSON.parse(h.state.internal.DB_ShopProof_proof_recover_01).consumedBy,'purchase_recover_01');
    }
});
console.log(count+' complete shop checks passed');
