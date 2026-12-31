import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { once } from 'node:events';
import { mkdtemp, readFile, rmdir, unlink, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import pg from 'pg';
import { adminConnection, apiSecrets } from './config.mjs';

const playerId = `verification-${randomUUID()}`;
const master = 'DB_Characters_v1';
const loadout = 'DB_Loadout_v1';
const profile = 'DB_Profile_v1';
const admin = new pg.Client(adminConnection());
await admin.connect();
const exportId = randomUUID().replaceAll('-', '');
const child = spawn(process.execPath, [fileURLToPath(new URL('./server.mjs', import.meta.url))], {
    env: { ...process.env, API_PORT: '0', DEV_PLAYER_ID: playerId, DEV_INVENTORY_GRANT_PLAYER: playerId },
    stdio: ['ignore', 'pipe', 'inherit'],
});
const exited = once(child, 'exit');
try {
    const [line] = await Promise.race([
        once(child.stdout, 'data', { signal: AbortSignal.timeout(10000) }),
        exited.then(() => { throw new Error('Verification API exited before listening'); }),
    ]);
    const port = /127\.0\.0\.1:(\d+)/.exec(String(line))?.[1];
    assert.ok(port, 'Verification API must listen on a test port');
    async function call(path, { body, authenticated = true } = {}) {
        const headers = { 'Content-Type': 'application/json' };
        if (authenticated) headers.Authorization = `Bearer ${apiSecrets.API_TOKEN}`;
        const response = await fetch(`http://127.0.0.1:${port}${path}`, {
            method: body ? 'POST' : 'GET', headers, body: body && JSON.stringify(body), signal: AbortSignal.timeout(5000),
        });
        return { status: response.status, data: await response.json() };
    }
    assert.equal((await call('/v1/character-state', { authenticated: false })).status, 401);
    assert.equal((await call('/v1/character-state')).status, 404);
    const command = (name, args = {}) => call('/v1/runtime/command', { body: { command: name, args } });
    assert.equal((await call('/v1/runtime/player')).data.revision, 0);
    assert.equal((await command('DB_RecoverPending')).data.code, 'NO_PENDING_TRANSACTION');
    assert.equal((await command('DB_LocalStateRules')).data.ok, true);
    const createArgs = { requestId: randomUUID(), classId: 'warrior', nickname: 'Dev verification' };
    const created = await command('DB_CreateProfile', createArgs);
    assert.equal(created.data.ok, true, JSON.stringify(created.data));
    assert.deepEqual(await command('DB_CreateProfile', createArgs), created);
    assert.match(created.data.displayName, /^Dev verification#[0-9]{5}$/);
    assert.equal((await call('/v1/runtime/player')).data.displayName, created.data.displayName);
    await admin.query('UPDATE game.players SET gold = 100 WHERE id = $1', [playerId]);
    const { data: original } = await call('/v1/character-state');
    const docs = [profile, loadout, master].map(key => ({ key, before: original.documents[key], json: original.documents[key] }));
    const trained = JSON.parse(original.documents[master]);
    trained.entries[0].attackMasteryLevel = '1';
    docs[2].json = JSON.stringify(trained);
    const request = { requestId: randomUUID(), revision: original.revision, expectedGold: 100, gold: 75, characterTrainingGold: 25, documents: docs };
    const save = body => call('/v1/character-state', { body });
    const invalid = await save({ ...request, requestId: randomUUID(), gold: 100 });
    assert.equal(invalid.data.code, 'INVALID_TRAINING_COST');
    assert.equal((await call('/v1/character-state')).data.gold, 100);

    const [saved, retry] = await Promise.all([save(request), save(request)]);
    assert.equal(saved.status, 200, JSON.stringify(saved.data));
    assert.deepEqual(retry, saved);
    assert.equal((await save({ ...request, gold: 74 })).data.code, 'REQUEST_ID_REUSED');
    assert.equal((await save({ ...request, requestId: randomUUID() })).data.code, 'LOCAL_STATE_CONFLICT');
    const { data: final } = await call('/v1/character-state');
    assert.equal(final.gold, 75);
    assert.equal(final.revision, original.revision + 1);
    assert.equal(final.documents[master], docs[2].json);
    const receipt = await admin.query('SELECT count(*)::integer AS count FROM game.character_save_receipts WHERE player_id = $1', [playerId]);
    assert.equal(receipt.rows[0].count, 1);
    const loadoutChanges = [profile, loadout, master].map(key => ({ key, before: final.documents[key], json: final.documents[key] }));
    const unequipped = JSON.parse(final.documents[loadout]);
    unequipped.entries[0].dragonIds[0] = null;
    loadoutChanges[1].json = JSON.stringify(unequipped);
    const runtimeSave = { requestId: randomUUID(), expectedGold: 75, gold: 75, characterTrainingGold: 0, documents: loadoutChanges };
    const runtimeResult = await command('DB_SaveCharacterState', runtimeSave);
    assert.equal(runtimeResult.data.ok, true, JSON.stringify(runtimeResult.data));
    assert.deepEqual(await command('DB_SaveCharacterState', runtimeSave), runtimeResult);

    const catalog = JSON.parse(await readFile(new URL('../PlayFab/shop-items.generated.json', import.meta.url), 'utf8'));
    const catalogVersion = catalog.version;
    const state = await command('DB_ShopState', { catalogVersion });
    assert.equal(state.data.shopState.ready, true);
    const cashOrAd = catalog.products.filter(item => item.priceCurrency >= 2).map(item => item.id);
    assert.ok(cashOrAd.length > 0);
    assert.ok(state.data.shopState.products.filter(item => cashOrAd.includes(item.productId)).every(item => !item.available));
    const product = catalog.products.find(item => item.priceCurrency === 1 && item.rewardType === 2);
    assert.ok(product);
    await admin.query('UPDATE game.players SET ruby = $2 WHERE id = $1', [playerId, product.referencePrice]);
    const quote = await command('DB_ShopPreview', { catalogVersion, productId: product.id });
    assert.equal(quote.data.ok, true, JSON.stringify(quote.data));
    const purchaseArgs = { catalogVersion, productId: product.id, quoteId: quote.data.shopQuote.quoteId, requestId: randomUUID() };
    const bought = await command('DB_ShopPurchase', purchaseArgs);
    assert.equal(bought.data.ok, true, JSON.stringify(bought.data));
    assert.deepEqual(await command('DB_ShopPurchase', purchaseArgs), bought);
    const wallet = (await call('/v1/runtime/player')).data;
    assert.equal(wallet.ruby, 0);
    assert.ok(wallet.gold > 75);

    const grantCommand = 'DB_GrantDeveloperInventory';
    const grantArgs = { requestId: randomUUID(), entries: [
        { kind: 'equipment', itemId: 'EQ_HELMET_S', grade: 'S', quantity: 2, enhancementLevel: 7, optionCount: 8, optionValue: 12 },
        { kind: 'dragon', itemId: 'fire', grade: 'S', quantity: 1, level: 75, skillCount: 11, investedGold: 333 },
        { kind: 'egg', grade: 'D', quantity: 3 },
        { kind: 'mineral', grade: 'A', quantity: 7 },
        { kind: 'fragment', itemId: 'book_cooldown', grade: 'D', quantity: 2 },
    ] };
    const unauthorizedGrant = await call('/v1/runtime/command', { authenticated: false, body: { command: grantCommand, args: grantArgs } });
    assert.equal(unauthorizedGrant.status, 401);
    const grant = await command(grantCommand, grantArgs);
    assert.equal(grant.data.code, 'DEVELOPER_INVENTORY_GRANTED', JSON.stringify(grant.data));
    const granted = (await call('/v1/runtime/player')).data;
    assert.equal(granted.gold, wallet.gold);
    assert.equal(granted.ruby, wallet.ruby);
    assert.equal(JSON.parse(granted.documents.DB_Equipment_000).items.length, 2);
    assert.equal(JSON.parse(granted.documents.DB_Dragons_000).items.length, 2);
    const resources = JSON.parse(granted.documents.DB_Resources_v1);
    assert.equal(resources.eggs[0].quantity, 3);
    assert.equal(resources.minerals[0].quantity, 7);
    assert.equal(resources.scrollFragments[0].quantity, 2);
    assert.equal((await command(grantCommand, grantArgs)).data.reloadRequired, true);
    const alteredGrant = { ...grantArgs, entries: [{ kind: 'mineral', grade: 'A', quantity: 1 }] };
    assert.equal((await command(grantCommand, alteredGrant)).data.code, 'REQUEST_ID_REUSED');
    assert.deepEqual((await call('/v1/runtime/player')).data, granted);

    const startArgs = { requestId: randomUUID(), slot: 0, grade: 'D' };
    const startTime = Math.floor(Date.now() / 1000);
    const started = await command('DB_StartHatching', startArgs);
    assert.equal(started.data.code, 'HATCH_STARTED', JSON.stringify(started.data));
    assert.deepEqual(await command('DB_StartHatching', startArgs), started);
    const hatchState = (await call('/v1/runtime/player')).data;
    assert.equal(hatchState.gold, granted.gold - 100);
    assert.equal(JSON.parse(hatchState.documents.DB_Resources_v1).eggs[0].quantity, 2);
    const nest = JSON.parse(hatchState.documents.DB_Nest_v1);
    const job = nest.jobs[0];
    assert.ok(job.completedAtUtc >= startTime + 180);
    assert.deepEqual(job.reward, { grade: 'D' });
    const claimArgs = { requestId: randomUUID(), jobId: job.id };
    assert.equal((await command('DB_ClaimNestJob', claimArgs)).data.code, 'NEST_NOT_READY');
    job.completedAtUtc = startTime - 1;
    const tamper = { requestId: randomUUID(), expectedGold: hatchState.gold, gold: hatchState.gold,
        documents: [{ key: 'DB_Nest_v1', before: hatchState.documents.DB_Nest_v1, json: JSON.stringify(nest) }] };
    assert.equal((await command('DB_CommitLocalState', tamper)).data.code, 'SERVER_MANAGED_TIMED_STATE');

    async function setTestDocument(key, document) {
        await admin.query('UPDATE game.players SET documents = documents || jsonb_build_object($2::text, $3::text) WHERE id = $1',
            [playerId, key, JSON.stringify(document)]);
    }
    await setTestDocument('DB_Nest_v1', nest);
    const claimed = await command('DB_ClaimNestJob', claimArgs);
    assert.equal(claimed.data.code, 'NEST_JOB_CLAIMED', JSON.stringify(claimed.data));
    assert.deepEqual(await command('DB_ClaimNestJob', claimArgs), claimed);
    const afterHatch = (await call('/v1/runtime/player')).data;
    assert.equal(JSON.parse(afterHatch.documents.DB_Dragons_000).items.length, 3);
    assert.equal(JSON.parse(afterHatch.documents.DB_Nest_v1).jobs.length, 0);

    const assign = { requestId: randomUUID(), action: 'Assign', slot: 0, dragonId: claimed.data.dragonId };
    const dispatch = await command('DB_ChangeDispatch', assign);
    assert.equal(dispatch.data.code, 'QUEST_UPDATED', JSON.stringify(dispatch.data));
    assert.deepEqual(await command('DB_ChangeDispatch', assign), dispatch);
    const stale = await command('DB_ChangeDispatch', { requestId: randomUUID(), action: 'Recall', slot: 0 });
    assert.equal(stale.data.code, 'QUEST_STATE_CONFLICT');
    const quest = JSON.parse((await call('/v1/runtime/player')).data.documents.DB_Quest_v1);
    quest.lastAccrualUtc -= 3600;
    await setTestDocument('DB_Quest_v1', quest);
    const dispatchClaim = { requestId: randomUUID(), action: 'Claim', slot: 0, expectedRevision: quest.revision };
    const dispatchReward = await command('DB_ChangeDispatch', dispatchClaim);
    assert.equal(dispatchReward.data.code, 'QUEST_UPDATED', JSON.stringify(dispatchReward.data));
    assert.deepEqual(await command('DB_ChangeDispatch', dispatchClaim), dispatchReward);
    const afterDispatch = (await call('/v1/runtime/player')).data;
    assert.equal(afterDispatch.gold, afterHatch.gold + 50);
    assert.equal(JSON.parse(afterDispatch.documents.DB_Quest_v1).slots[0].accruedGold, 0);

    const fixture = { playFabId: exportId, combined: { PlayFabId: exportId, InfoResultPayload: {
        UserReadOnlyData: Object.fromEntries(Object.entries(wallet.documents).map(([key, Value]) => [key, { Value }])),
        UserVirtualCurrency: { GD: wallet.gold, RB: wallet.ruby }, UserInventory: [],
    } }, internal: { Data: {} } };
    const directory = await mkdtemp(join(tmpdir(), 'dragonbreeder-stage-'));
    const fixtureFile = join(directory, 'snapshot.json');
    try {
        await writeFile(fixtureFile, JSON.stringify(fixture), { flag: 'wx', mode: 0o600 });
        const script = fileURLToPath(new URL('./stage-playfab-export.mjs', import.meta.url));
        async function stage(...args) {
            const process = spawn(processPath, [script, fixtureFile, ...args], { stdio: 'ignore' });
            const [code] = await once(process, 'exit');
            assert.equal(code, 0);
        }
        const processPath = process.execPath;
        await stage();
        const countStaged = () => admin.query('SELECT 1 FROM game.playfab_import_staging WHERE playfab_id = $1', [exportId]);
        assert.equal((await countStaged()).rowCount, 0);
        await stage('--stage');
        await stage('--stage');
        assert.equal((await countStaged()).rowCount, 1);
    } finally {
        await unlink(fixtureFile);
        await rmdir(directory);
    }
    console.log('PASS runtime profile, character and shop retries, developer grants, hatching and dispatch authority and retries, and PlayFab staging');
} finally {
    child.kill();
    await exited;
    try {
        await admin.query('DELETE FROM game.playfab_import_staging WHERE playfab_id = $1', [exportId]);
        await admin.query('DELETE FROM game.command_receipts WHERE player_id = $1', [playerId]);
        await admin.query('DELETE FROM game.character_save_receipts WHERE player_id = $1', [playerId]);
        await admin.query('DELETE FROM game.players WHERE id = $1', [playerId]);
    } finally {
        await admin.end();
    }
}
