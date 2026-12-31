import { createHash, randomInt } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { createContext, Script } from 'node:vm';
import { isDeepStrictEqual } from 'node:util';

const bundle = readFileSync(new URL('../PlayFab/dragonbreeder.deploy.js', import.meta.url), 'utf8');
const timedCommands = readFileSync(new URL('./timed-commands.js', import.meta.url), 'utf8');
const program = new Script(`${bundle}\n${timedCommands}`, { filename: 'dragonbreeder-runtime.js' });
const invoke = new Script('handlers[command](args)');
const requestPattern = /^[A-Za-z0-9_-]{8,80}$/;
const taggedNicknamePattern = /^[^#]+#[0-9]{5}$/;
// Developer grants already keep a durable receipt with a normalized request signature.
const receiptExempt = new Set(['DB_ShopPreview', 'DB_ShopRecover', 'DB_ResumeTransaction', 'DB_RecoverPending', 'DB_GrantDeveloperInventory']);
const shopConfig = JSON.stringify({ enabled: true, googlePlayVerifiedPurchases: false, adMobVerifiedRewards: false });
const newPlayerCommands = new Set(['DB_CreateProfile', 'DB_LocalStateRules', 'DB_RecoverPending']);
const timedMutations = new Set(['DB_StartHatching', 'DB_UnlockHatchSlot', 'DB_ClaimNestJob', 'DB_ChangeDispatch']);
const timedDocumentKeys = new Set(['DB_Nest_v1', 'DB_Quest_v1']);

function readData(documents, keys) {
    const selected = keys ?? Object.keys(documents);
    return { Data: Object.fromEntries(selected.filter(key => Object.hasOwn(documents, key)).map(key => [key, { Value: documents[key] }])) };
}

function writeData(documents, request) {
    for (const [key, value] of Object.entries(request.Data ?? {})) documents[key] = value;
    for (const key of request.KeysToRemove ?? []) delete documents[key];
    return {};
}

function runCommand(player, command, args, developerGrantPlayer) {
    function updateCurrency({ VirtualCurrency, Amount }, direction) {
        const key = { GD: 'gold', RB: 'ruby' }[VirtualCurrency];
        if (!key || !Number.isSafeInteger(Amount) || Amount < 0) throw new Error('INVALID_CURRENCY_CHANGE');
        const balance = player[key] + direction * Amount;
        if (balance < 0 || balance > 2147483647) throw new Error('INVALID_CURRENCY_BALANCE');
        player[key] = balance;
        return { Balance: balance };
    }

    const titleData = { DB_ShopRuntime_v1: shopConfig };
    if (developerGrantPlayer) {
        titleData.DB_DeveloperInventory_v1 = JSON.stringify({ enabled: true, allowedPlayFabIds: [developerGrantPlayer], maxItemsPerRequest: 500 });
    }
    const server = {
        GetTitleData: ({ Keys }) => ({ Data: Object.fromEntries(Keys.filter(key => Object.hasOwn(titleData, key)).map(key => [key, titleData[key]])) }),
        GetUserAccountInfo: () => ({ UserInfo: { TitleInfo: { DisplayName: player.display_name } } }),
        GetUserReadOnlyData: ({ Keys }) => readData(player.documents, Keys),
        GetUserInternalData: ({ Keys }) => readData(player.internal_documents, Keys),
        GetUserInventory: () => ({ Inventory: [], VirtualCurrency: { GD: player.gold, RB: player.ruby } }),
        UpdateUserReadOnlyData: request => writeData(player.documents, request),
        UpdateUserInternalData: request => writeData(player.internal_documents, request),
        AddUserVirtualCurrency: request => updateCurrency(request, 1),
        SubtractUserVirtualCurrency: request => updateCurrency(request, -1),
    };
    const log = { error: () => console.error(`Development game command failed: ${command}`) };
    const context = createContext({ handlers: {}, server, log, serverRandomInt: randomInt, currentPlayerId: player.id, command, args });
    program.runInContext(context, { timeout: 2000 });
    if (!Object.hasOwn(context.handlers, command)) {
        return { ok: false, code: 'COMMAND_UNAVAILABLE' };
    }
    const response = invoke.runInContext(context, { timeout: 2000 });
    return typeof response === 'string' ? JSON.parse(response) : response;
}

export async function runtimeSnapshot(pool, playerId) {
    const { rows: [player] } = await pool.query('SELECT display_name, revision, gold, ruby, documents FROM game.players WHERE id = $1', [playerId]);
    return { ok: true, playerId, displayName: player?.display_name, revision: player?.revision ?? 0,
        gold: player?.gold ?? 0, ruby: player?.ruby ?? 0, documents: player?.documents ?? {} };
}

export async function runtimeCommand(pool, playerId, { command, args }, developerGrantPlayer) {
    if (typeof command !== 'string' || !/^DB_[A-Za-z]{1,48}$/.test(command) || !args || typeof args !== 'object' || Array.isArray(args)) {
        return { ok: false, code: 'INVALID_COMMAND' };
    }
    if (timedMutations.has(command) && (typeof args.requestId !== 'string' || !requestPattern.test(args.requestId))) {
        return { ok: false, code: 'INVALID_REQUEST_ID' };
    }
    const client = await pool.connect();
    try {
        await client.query('BEGIN');
        // Serialize first profile creation as well as mutations of an existing row.
        await client.query('SELECT pg_advisory_xact_lock(hashtextextended($1, 0))', [playerId]);
        const { rows: [stored] } = await client.query('SELECT * FROM game.players WHERE id = $1 FOR UPDATE', [playerId]);
        const player = stored ? structuredClone(stored) : { id: playerId, revision: 0, gold: 0, ruby: 0, documents: {}, internal_documents: {}, display_name: null };
        let nickname;
        if (command === 'DB_CreateProfile') {
            nickname = typeof args.nickname === 'string' ? args.nickname.trim() : '';
            const tagged = taggedNicknamePattern.test(nickname);
            if (!nickname || (tagged ? nickname.length > 30 : nickname.length > 24 || nickname.includes('#'))) {
                await client.query('ROLLBACK');
                return { ok: false, code: 'INVALID_NICKNAME' };
            }
        }

        const recordReceipt = !receiptExempt.has(command) && typeof args.requestId === 'string' && requestPattern.test(args.requestId);
        const hash = recordReceipt ? createHash('sha256').update(JSON.stringify(args)).digest('hex') : null;
        if (recordReceipt && stored) {
            const { rows: [receipt] } = await client.query(
                'SELECT payload_hash, response, revision FROM game.command_receipts WHERE player_id = $1 AND command = $2 AND request_id = $3',
                [playerId, command, args.requestId],
            );
            if (receipt) {
                await client.query('COMMIT');
                if (receipt.payload_hash !== hash) return { ok: false, code: 'REQUEST_ID_CONFLICT' };
                return receipt.revision === player.revision ? receipt.response : { ...receipt.response, reloadRequired: true, changes: [], balances: [] };
            }
        }

        if (!stored && !newPlayerCommands.has(command)) {
            await client.query('ROLLBACK');
            return { ok: false, code: 'PROFILE_NOT_FOUND' };
        }
        if ((command === 'DB_CommitLocalState' || command === 'DB_SaveCharacterState') &&
            Array.isArray(args.documents) && args.documents.some(doc => timedDocumentKeys.has(doc?.key))) {
            await client.query('ROLLBACK');
            return { ok: false, code: 'SERVER_MANAGED_TIMED_STATE' };
        }
        if (command === 'DB_CreateProfile') {
            player.display_name ??= taggedNicknamePattern.test(nickname)
                ? nickname
                : `${nickname}#${String(randomInt(100000)).padStart(5, '0')}`;
        }
        const result = runCommand(player, command, args, developerGrantPlayer);
        if (!result?.ok) {
            await client.query('ROLLBACK');
            return result ?? { ok: false, code: 'EMPTY_COMMAND_RESPONSE' };
        }
        if (!stored && !player.documents.DB_Profile_v1) {
            await client.query('COMMIT');
            return result;
        }
        if (!isDeepStrictEqual(player, stored)) {
            player.revision += 1;
            await client.query(`INSERT INTO game.players (id, revision, gold, ruby, documents, internal_documents, display_name)
                VALUES ($1, $2, $3, $4, $5, $6, $7) ON CONFLICT (id) DO UPDATE SET revision = EXCLUDED.revision,
                gold = EXCLUDED.gold, ruby = EXCLUDED.ruby, documents = EXCLUDED.documents,
                internal_documents = EXCLUDED.internal_documents, display_name = EXCLUDED.display_name`,
            [playerId, player.revision, player.gold, player.ruby, player.documents, player.internal_documents, player.display_name]);
        }
        if (recordReceipt) {
            await client.query('INSERT INTO game.command_receipts VALUES ($1, $2, $3, $4, $5, $6)',
                [playerId, command, args.requestId, hash, result, player.revision]);
        }
        await client.query('COMMIT');
        return result;
    } catch (error) {
        await client.query('ROLLBACK');
        throw error;
    } finally {
        client.release();
    }
}
