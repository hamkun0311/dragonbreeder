import { createHash } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import pg from 'pg';

const [filename, action, extra] = process.argv.slice(2);
if (!filename || extra || (action && action !== '--stage')) {
    throw new Error('Usage: node stage-playfab-export.mjs snapshot.json [--stage]');
}

const source = JSON.parse(await readFile(filename, 'utf8'));
const account = source.combined?.data ?? source.combined;
const info = account?.InfoResultPayload;
const privateData = source.internal?.data ?? source.internal;
const playFabId = account?.PlayFabId ?? info?.AccountInfo?.PlayFabId;
if (typeof playFabId !== 'string' || !/^[A-Za-z0-9]{1,64}$/.test(playFabId) || source.playFabId !== playFabId ||
    !info?.UserReadOnlyData || !info.UserVirtualCurrency || !privateData?.Data ||
    (info.AccountInfo?.PlayFabId && info.AccountInfo.PlayFabId !== playFabId) ||
    (privateData.PlayFabId && privateData.PlayFabId !== playFabId)) {
    throw new Error('Export is missing linked account information, balances or player documents');
}

function documents(records) {
    return Object.fromEntries(Object.keys(records).sort().map(key => {
        const value = records[key]?.Value;
        if (typeof value !== 'string') throw new Error('Invalid exported document');
        return [key, value];
    }));
}

const publicDocuments = documents(info.UserReadOnlyData);
const internalDocuments = documents(privateData.Data);
for (const key of ['DB_Profile_v1', 'DB_Characters_v1', 'DB_Loadout_v1']) {
    if (!publicDocuments[key] || JSON.parse(publicDocuments[key])?.schemaVersion !== 1) {
        throw new Error(`Missing or unsupported document: ${key}`);
    }
}
if (internalDocuments.DB_Transaction_v1 && JSON.parse(internalDocuments.DB_Transaction_v1)?.pending) {
    throw new Error('Resolve the source pending transaction and export a fresh snapshot');
}
const balances = info.UserVirtualCurrency;
for (const [key, value] of Object.entries(balances)) {
    if (!Number.isInteger(value) || value < 0 || value > 2147483647 || (!['GD', 'RB'].includes(key) && value !== 0)) {
        throw new Error('Export has an unsupported wallet balance');
    }
}
if (!Array.isArray(info.UserInventory) || info.UserInventory.length !== 0) {
    throw new Error('The export must include the legacy item inventory for verification. Non-empty legacy inventories require a migration mapping.');
}
const snapshot = { playFabId, displayName: info.AccountInfo?.TitleInfo?.DisplayName ?? null,
    gold: balances.GD ?? 0, ruby: balances.RB ?? 0, documents: publicDocuments, internalDocuments };
const hash = createHash('sha256').update(JSON.stringify(snapshot)).digest('hex');

if (action === '--stage') {
    const { adminConnection } = await import('./config.mjs');
    const client = new pg.Client(adminConnection());
    await client.connect();
    try {
        const staged = await client.query(`INSERT INTO game.playfab_import_staging (playfab_id, snapshot_hash, snapshot)
            VALUES ($1, $2, $3) ON CONFLICT (playfab_id) DO UPDATE SET snapshot_hash = EXCLUDED.snapshot_hash
            WHERE game.playfab_import_staging.snapshot_hash = EXCLUDED.snapshot_hash RETURNING playfab_id`, [playFabId, hash, snapshot]);
        if (!staged.rowCount) throw new Error('A different snapshot is already staged for this account');
    } finally {
        await client.end();
    }
}
console.log(JSON.stringify({ mode: action ? 'staged' : 'dry-run', snapshotHash: hash,
    documents: Object.keys(publicDocuments).length, internalDocuments: Object.keys(internalDocuments).length }));
