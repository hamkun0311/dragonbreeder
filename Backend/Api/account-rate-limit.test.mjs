import assert from 'node:assert/strict';
import test from 'node:test';
import { createAccountRateLimit, runtimeRateBucket } from './account-rate-limit.mjs';

test('development leaves requests unrestricted', () => {
    const limit = createAccountRateLimit('off');
    for (let i = 0; i < 120; i++) assert.equal(limit('developer', 'write'), 0);
});

test('account quotas allow bursts and refill each bucket independently', () => {
    let time = 0;
    const limit = createAccountRateLimit('account', () => time);
    for (let i = 0; i < 20; i++) assert.equal(limit('a', 'write'), 0);
    assert.equal(limit('a', 'write'), 1);
    assert.equal(limit('b', 'write'), 0);
    for (let i = 0; i < 60; i++) assert.equal(limit('a', 'read'), 0);
    assert.equal(limit('a', 'read'), 1);

    time = 99;
    assert.equal(limit('a', 'write'), 1);
    time = 100;
    assert.equal(limit('a', 'write'), 0);
    assert.equal(limit('a', 'write'), 1);
    for (let i = 0; i < 3; i++) assert.equal(limit('a', 'read'), 0);
    assert.equal(limit('a', 'read'), 1);

    time = 65_000;
    for (let i = 0; i < 20; i++) assert.equal(limit('a', 'write'), 0);
    assert.equal(limit('a', 'write'), 1);
});

test('read-only commands use the read quota and recovery uses the write quota', () => {
    for (const command of ['DB_LocalStateRules', 'DB_ShopState', 'DB_ShopPreview', 'DB_PreviewDragonGrowth', 'DB_PreviewEquipmentSale']) {
        assert.equal(runtimeRateBucket(command), 'read');
    }
    for (const command of ['DB_SaveCharacterState', 'DB_ShopPurchase', 'DB_ShopRecover', 'DB_RecoverPending', 'UNKNOWN']) {
        assert.equal(runtimeRateBucket(command), 'write');
    }
    assert.throws(() => createAccountRateLimit('mistyped'), /API_RATE_LIMIT_MODE/);
});
