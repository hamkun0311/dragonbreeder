'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm');
const exported = {exports: {}};
vm.runInNewContext(fs.readFileSync(path.join(__dirname, 'dragonbreeder.cloud.test.js'), 'utf8')
    .split('const harness = createHarness();')[0] + '\nmodule.exports=createHarness;',
    {require, __dirname, module: exported});
let checks = 0;
function test(name, run) { run(); checks++; console.log('PASS ' + name); }
function make() {
    const h = exported.exports(process.argv[2] || 'dragonbreeder.cloud.js');
    h.state.currency = {GD: 1000, RB: 17};
    h.state.title.DB_DeveloperInventory_v1 = JSON.stringify({enabled: true, allowedPlayFabIds: ['TESTPLAYER'], maxItemsPerRequest: 500});
    h.state.readOnly.DB_Profile_v1 = JSON.stringify({schemaVersion: 1, activeClassId: 'warrior'});
    h.state.readOnly.DB_Resources_v1 = JSON.stringify({schemaVersion: 1, eggs: [], minerals: [], scrollFragments: []});
    h.state.readOnly.DB_Progress_v1 = JSON.stringify({schemaVersion: 1, codex: [], pity: [], research: []});
    h.state.readOnly.DB_Equipment_000 = JSON.stringify({schemaVersion: 1, items: []});
    return h;
}
const grant = {requestId: 'json_payload_grant_0001', entries: [{kind: 'equipment', itemId: 'EQ_HELMET_S', grade: 'S',
    quantity: 80, enhancementLevel: 7, optionCount: 8, optionValue: 12}]};
function inventory(h) {
    return Object.entries(h.state.readOnly).filter(([key]) => /^DB_Equipment_\d{3}$/.test(key))
        .flatMap(([, value]) => JSON.parse(value).items);
}
function verifyGrant(h) {
    const items = inventory(h);
    assert.equal(items.length, 80);
    assert.equal(new Set(items.map(item => item.instanceId)).size, 80);
    assert.equal(h.state.currencyCalls, 0);
    assert.deepEqual(h.state.currency, {GD: 1000, RB: 17});
}
function payloadKeys(h) { return Object.keys(h.state.internal).filter(key => key.startsWith('DB_TransactionPayload_')).sort(); }

test('escaped Unicode/control text round-trips within the encoded-byte budget', () => {
    const h = make();
    const text = ('한글🐉"\\\n\t\u0000\b\f\r/' + 'x'.repeat(21)).repeat(1000);
    for (const limit of [64, 127, 6000]) {
        const parts = h.context.dbUtf8Chunks(text, limit, true);
        assert.ok(parts.length > 1);
        assert.equal(parts.map(value => {
            assert.ok(Buffer.byteLength(value, 'utf8') <= limit);
            const part = JSON.parse(value);
            assert.equal(part.schemaVersion, 1);
            for (let i = 0; i < part.text.length; i++) {
                const code = part.text.charCodeAt(i);
                if (code >= 0xD800 && code <= 0xDBFF) {
                    assert.ok(i + 1 < part.text.length);
                    const low = part.text.charCodeAt(++i);
                    assert.ok(low >= 0xDC00 && low <= 0xDFFF);
                } else assert.ok(code < 0xDC00 || code > 0xDFFF);
            }
            return part.text;
        }).join(''), text);
    }
});
test('large developer grant uses individually valid JSON parts and stable retry receipts', () => {
    const h = make();
    assert.equal(h.call('DB_GrantDeveloperInventory', grant).ok, true);
    verifyGrant(h);
    assert.ok(payloadKeys(h).length > 1);
    payloadKeys(h).forEach(key => assert.equal(JSON.parse(h.state.internal[key]).schemaVersion, 1));
    const saved = JSON.stringify(h.state.readOnly);
    assert.equal(h.call('DB_GrantDeveloperInventory', grant).reloadRequired, true);
    assert.equal(JSON.stringify(h.state.readOnly), saved);
});
for (const fault of ['payload-part', 'payload-response-loss', 'journal-before', 'journal-response-loss', 'rate-limit']) {
    test('same request recovers ' + fault + ' without duplicate grants', () => {
        const h = make(), update = h.context.server.UpdateUserInternalData;
        let armed = true, parts = 0;
        h.context.server.UpdateUserInternalData = request => {
            const keys = Object.keys(request.Data);
            const part = keys.some(key => key.startsWith('DB_TransactionPayload_'));
            if (part) parts++;
            const journal = request.Data.DB_Transaction_v1 && JSON.parse(request.Data.DB_Transaction_v1);
            const hit = armed && ((part && parts === 2 && ['payload-part', 'payload-response-loss', 'rate-limit'].includes(fault)) ||
                (journal?.pending?.payloadParts && ['journal-before', 'journal-response-loss'].includes(fault)));
            if (hit) {
                armed = false;
                if (fault.endsWith('response-loss')) update(request);
                if (fault === 'rate-limit') throw {apiErrorInfo: {code: 429, error: 'DataUpdateRateExceeded', retryAfterSeconds: 7}};
                throw Error('SIMULATED_PAYLOAD_WRITE_FAILURE');
            }
            return update(request);
        };
        const failed = h.call('DB_GrantDeveloperInventory', grant);
        assert.equal(failed.ok, false);
        if (fault === 'rate-limit') assert.equal(failed.code, 'RATE_LIMITED');
        assert.equal(inventory(h).length, 0);
        assert.equal(h.state.currencyCalls, 0);
        assert.equal(h.call('DB_GrantDeveloperInventory', grant).ok, true);
        verifyGrant(h);
        assert.equal(h.call('DB_GrantDeveloperInventory', grant).reloadRequired, true);
        verifyGrant(h);
    });
}
for (const fault of ['failNextReadOnlyWrite', 'failNextDeveloperReceiptWrite']) {
    test('large prepared transaction survives ' + fault + ' and disabled developer access', () => {
        const h = make(); h.state[fault] = true;
        assert.equal(h.call('DB_GrantDeveloperInventory', grant).ok, false);
        const pending = h.context.dbReadTransaction().pending;
        assert.equal(pending.requestId, grant.requestId);
        assert.equal(pending.payloadEncoding, 'json-v1');
        assert.ok(pending.payloadParts > 1);
        const writes = JSON.stringify(pending.writes);
        h.state.title.DB_DeveloperInventory_v1 = JSON.stringify({enabled: false});
        assert.equal(h.call('DB_RecoverPending', {}).ok, true);
        verifyGrant(h);
        for (const [key, value] of Object.entries(JSON.parse(writes))) assert.equal(h.state.readOnly[key], value);
        assert.equal(h.call('DB_GrantDeveloperInventory', grant).reloadRequired, true);
    });
}
test('legacy raw-fragment journal remains recoverable without rewriting old parts', () => {
    const h = make(); h.state.failNextReadOnlyWrite = true;
    assert.equal(h.call('DB_GrantDeveloperInventory', grant).ok, false);
    const journal = JSON.parse(h.state.internal.DB_Transaction_v1);
    payloadKeys(h).forEach(key => { h.state.internal[key] = JSON.parse(h.state.internal[key]).text; });
    delete journal.pending.payloadEncoding;
    h.state.internal.DB_Transaction_v1 = JSON.stringify(journal);
    const legacy = payloadKeys(h).map(key => h.state.internal[key]);
    assert.equal(h.call('DB_RecoverPending', {}).ok, true);
    verifyGrant(h);
    assert.deepEqual(payloadKeys(h).map(key => h.state.internal[key]), legacy);
});
for (const fault of ['missing', 'invalid-json', 'wrong-text-type', 'unknown-encoding', 'null-encoding', 'false-encoding',
    'empty-encoding', 'zero-count', 'fractional-count', 'excessive-count', 'array-writes', 'string-writes']) {
    test('reject corrupt part ' + fault + ' before any grant or debit', () => {
        const h = make(); h.state.failNextReadOnlyWrite = true;
        assert.equal(h.call('DB_GrantDeveloperInventory', grant).ok, false);
        const key = payloadKeys(h)[0];
        if (fault === 'missing') delete h.state.internal[key];
        if (fault === 'invalid-json') h.state.internal[key] = '{broken';
        if (fault === 'wrong-text-type') h.state.internal[key] = JSON.stringify({schemaVersion: 1, text: 7});
        if (fault === 'unknown-encoding') {
            const journal = JSON.parse(h.state.internal.DB_Transaction_v1);
            journal.pending.payloadEncoding = 'unknown'; h.state.internal.DB_Transaction_v1 = JSON.stringify(journal);
        }
        if (['null-encoding', 'false-encoding', 'empty-encoding', 'zero-count', 'fractional-count', 'excessive-count', 'array-writes', 'string-writes'].includes(fault)) {
            const journal = JSON.parse(h.state.internal.DB_Transaction_v1);
            if (fault === 'null-encoding') journal.pending.payloadEncoding = null;
            if (fault === 'false-encoding') journal.pending.payloadEncoding = false;
            if (fault === 'empty-encoding') journal.pending.payloadEncoding = '';
            if (fault === 'zero-count') journal.pending.payloadParts = 0;
            if (fault === 'fractional-count') journal.pending.payloadParts = 1.5;
            if (fault === 'excessive-count') journal.pending.payloadParts = 1001;
            if (fault === 'array-writes' || fault === 'string-writes') {
                journal.pending.payloadParts = 1;
                h.state.internal[key] = JSON.stringify({schemaVersion: 1, text: JSON.stringify(fault === 'array-writes' ? [] : 'wrong')});
            }
            h.state.internal.DB_Transaction_v1 = JSON.stringify(journal);
        }
        const before = JSON.stringify(h.state.readOnly), journal = h.state.internal.DB_Transaction_v1;
        assert.equal(h.call('DB_RecoverPending', {}).ok, false);
        assert.equal(JSON.stringify(h.state.readOnly), before);
        assert.equal(h.state.internal.DB_Transaction_v1, journal);
        assert.equal(h.state.currencyCalls, 0);
    });
}
test('large currency transaction preserves the same payload and debits once after response loss', () => {
    const h = make();
    const documents = [0, 1].map(page => {
        const key = 'DB_Equipment_00' + page;
        return {key, before: h.state.readOnly[key] ?? null, json: JSON.stringify({schemaVersion: 1,
            items: Array.from({length: 40}, (_, i) => ({instanceId: 'item_' + page + '_' + i, itemType: 'Sword', equipmentSlot: 'Weapon', grade: 'D'}))})};
    });
    const request = {requestId: 'payload_currency_0001', expectedGold: 1000, gold: 990, documents};
    h.state.failAfterCurrencyWrite = true;
    assert.equal(h.call('DB_CommitLocalState', request).ok, false);
    const payload = payloadKeys(h).map(key => h.state.internal[key]);
    assert.equal(h.call('DB_CommitLocalState', request).ok, true);
    assert.equal(h.state.currency.GD, 990);
    assert.equal(h.state.currencyCalls, 1);
    assert.equal(inventory(h).length, 80);
    assert.deepEqual(payloadKeys(h).map(key => h.state.internal[key]), payload);
    assert.equal(h.call('DB_CommitLocalState', request).reloadRequired, true);
    assert.equal(h.state.currencyCalls, 1);
});
console.log(checks + ' transaction payload regression scenarios passed');
