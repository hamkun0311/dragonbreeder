import { createHash, randomUUID, timingSafeEqual } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { runInNewContext } from 'node:vm';
import pg from 'pg';
import { apiSecrets, database } from './config.mjs';
import { runtimeCommand, runtimeSnapshot } from './runtime.mjs';
import { createAccountRateLimit, runtimeRateBucket } from './account-rate-limit.mjs';

// Reuse the existing validation and training rules without calling PlayFab services.
const rulesSource = readFileSync(new URL('../PlayFab/dragonbreeder.cloud.js', import.meta.url), 'utf8');
const rules = runInNewContext(`${rulesSource}\n;({
    CLASS_IDS, dbCheckRequestId, dbValue, dbValidateCharacterSnapshot, dbCharacterTrainingCost,
});`, { handlers: {} }, { filename: 'dragonbreeder.cloud.js' });

const profileKey = 'DB_Profile_v1';
const loadoutKey = 'DB_Loadout_v1';
const charactersKey = 'DB_Characters_v1';
const characterKeys = [profileKey, loadoutKey, charactersKey];
const playerId = process.env.DEV_PLAYER_ID ?? 'local-developer';
const developerGrantPlayer = process.env.DEV_INVENTORY_GRANT_PLAYER ?? apiSecrets.DEV_INVENTORY_GRANT_PLAYER;
const port = Number(process.env.API_PORT ?? 18080);
const authorization = Buffer.from(`Bearer ${apiSecrets.API_TOKEN}`);
const accountRateLimit = createAccountRateLimit(process.env.API_RATE_LIMIT_MODE ?? apiSecrets.API_RATE_LIMIT_MODE ?? 'off');
const pool = new pg.Pool({ ...database, user: 'dragonbreeder_api', password: apiSecrets.API_DB_PASSWORD, max: 5 });
pool.on('error', error => console.error('Database pool error:', error.code ?? error.name));

class ApiError extends Error {
    constructor(status, code) {
        super(code);
        this.status = status;
        this.code = code;
    }
}

function json(response, status, body, extraHeaders = {}) {
    response.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store',
        'X-DragonBreeder-Server-Utc-Ms': String(Date.now()), ...extraHeaders });
    response.end(JSON.stringify(body));
}

function rateLimited(response, accountId, bucket) {
    const retryAfter = accountRateLimit(accountId, bucket);
    if (!retryAfter) return false;
    json(response, 429, { ok: false, code: 'RATE_LIMITED', retryAfterSeconds: retryAfter }, { 'Retry-After': String(retryAfter) });
    return true;
}

async function readBody(request) {
    let bytes = 0;
    const chunks = [];
    for await (const chunk of request) {
        bytes += chunk.length;
        if (bytes > 2 * 1024 * 1024 + 1024) throw new ApiError(413, 'BODY_TOO_LARGE');
        chunks.push(chunk);
    }
    try {
        const body = JSON.parse(Buffer.concat(chunks).toString('utf8'));
        if (!body || typeof body !== 'object' || Array.isArray(body)) throw new Error();
        return body;
    } catch {
        throw new ApiError(400, 'INVALID_JSON');
    }
}

function playerState(player) {
    if (!player) throw new ApiError(404, 'PROFILE_NOT_FOUND');
    return { ok: true, revision: player.revision, gold: player.gold, ruby: player.ruby, documents: player.documents };
}

async function createProfile(body) {
    const { classId } = body;
    if (!rules.CLASS_IDS.includes(classId)) throw new ApiError(400, 'INVALID_CLASS');
    const dragonId = randomUUID();
    const documents = Object.fromEntries(Object.entries({
        [profileKey]: { schemaVersion: 1, createdAtUtc: new Date().toISOString(), activeClassId: classId },
        [charactersKey]: { schemaVersion: 1, entries: [{ classId, attackMasteryLevel: '0', hpMasteryLevel: '0' }] },
        DB_Dragons_000: { schemaVersion: 1, items: [
            { instanceId: dragonId, speciesId: 'fire', grade: 'D', level: '1', skillIds: ['fire'], investedGold: '0', locked: false },
        ] },
        [loadoutKey]: { schemaVersion: 1, entries: [{ classId, equipmentIds: Array(8).fill(null), dragonIds: [dragonId, null, null] }] },
        DB_Resources_v1: { schemaVersion: 1, eggs: [], minerals: [], scrollFragments: [] },
        DB_Progress_v1: { schemaVersion: 1, unlockedRegionId: 'D', research: [], codex: [], pity: [] },
        DB_Quest_v1: { schemaVersion: 1, dispatchSlots: Array(6).fill(null) },
    }).map(([key, value]) => [key, JSON.stringify(value)]));
    const result = await pool.query(
        'INSERT INTO game.players (id, documents) VALUES ($1, $2) ON CONFLICT DO NOTHING RETURNING *', [playerId, documents],
    );
    if (!result.rowCount) throw new ApiError(409, 'PROFILE_EXISTS');
    return playerState(result.rows[0]);
}

function snapshotDocuments(body) {
    if (!rules.dbCheckRequestId(body.requestId) || !Number.isSafeInteger(body.revision) || body.revision < 1) {
        throw new ApiError(400, 'INVALID_REQUEST');
    }
    if (!Array.isArray(body.documents) || body.documents.length !== characterKeys.length) {
        throw new ApiError(400, 'INVALID_CHARACTER_SNAPSHOT');
    }
    const writes = {};
    for (const doc of body.documents) {
        if (!doc || !characterKeys.includes(doc.key) || Object.hasOwn(writes, doc.key) || typeof doc.before !== 'string' ||
            typeof doc.json !== 'string' || Buffer.byteLength(doc.json) > 8192) {
            throw new ApiError(400, 'INVALID_LOCAL_DOCUMENT');
        }
        try {
            const parsed = JSON.parse(doc.json);
            if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) throw new Error();
        } catch {
            throw new ApiError(400, 'INVALID_LOCAL_DOCUMENT');
        }
        writes[doc.key] = doc.json;
    }
    return writes;
}

async function saveCharacterState(body) {
    const writes = snapshotDocuments(body);
    const fingerprint = createHash('sha256').update(JSON.stringify(body)).digest('hex');
    const client = await pool.connect();
    try {
        await client.query('BEGIN');
        const { rows: [player] } = await client.query('SELECT * FROM game.players WHERE id = $1 FOR UPDATE', [playerId]);
        if (!player) throw new ApiError(404, 'PROFILE_NOT_FOUND');

        const { rows: [receipt] } = await client.query(
            'SELECT payload_hash, response FROM game.character_save_receipts WHERE player_id = $1 AND request_id = $2', [playerId, body.requestId],
        );
        if (receipt) {
            if (receipt.payload_hash !== fingerprint) throw new ApiError(409, 'REQUEST_ID_REUSED');
            await client.query('COMMIT');
            return receipt.response;
        }
        if (player.revision !== body.revision || body.documents.some(doc => doc.before !== player.documents[doc.key])) {
            throw new ApiError(409, 'LOCAL_STATE_CONFLICT');
        }
        if (body.expectedGold !== player.gold) throw new ApiError(409, 'LOCAL_CURRENCY_CONFLICT');

        const current = { Data: Object.fromEntries(Object.entries(player.documents).map(([key, Value]) => [key, { Value }])) };
        const validation = rules.dbValidateCharacterSnapshot(current, writes);
        if (validation) throw new ApiError(422, validation.code);
        const trainingGold = rules.dbCharacterTrainingCost(JSON.parse(player.documents[charactersKey]), JSON.parse(writes[charactersKey]));
        if (trainingGold === null || trainingGold !== body.characterTrainingGold || player.gold < trainingGold ||
            body.gold !== player.gold - trainingGold) {
            throw new ApiError(422, 'INVALID_TRAINING_COST');
        }

        const changed = body.documents.filter(doc => doc.before !== doc.json);
        const revision = player.revision + (changed.length ? 1 : 0);
        if (changed.length) {
            await client.query('UPDATE game.players SET revision = $2, gold = $3, documents = documents || $4 WHERE id = $1',
                [playerId, revision, body.gold, writes]);
        }
        const result = { ok: true, code: 'CHARACTER_STATE_SAVED', revision,
            changes: changed.map(({ key, json: value }) => ({ key, json: value })), balances: [{ code: 'GD', value: body.gold }] };
        await client.query('INSERT INTO game.character_save_receipts VALUES ($1, $2, $3, $4)', [playerId, body.requestId, fingerprint, result]);
        await client.query('COMMIT');
        return result;
    } catch (error) {
        await client.query('ROLLBACK');
        throw error;
    } finally {
        client.release();
    }
}

const server = createServer(async (request, response) => {
    try {
        const route = `${request.method} ${request.url}`;
        if (route === 'GET /healthz') {
            await pool.query('SELECT 1 FROM game.players LIMIT 1');
            return json(response, 200, { ok: true, service: 'dragonbreeder-dev-api' });
        }
        const provided = Buffer.from(request.headers.authorization ?? '');
        if (provided.length !== authorization.length || !timingSafeEqual(provided, authorization)) {
            throw new ApiError(401, 'UNAUTHORIZED');
        }
        if (route === 'GET /v1/runtime/player') {
            if (rateLimited(response, playerId, 'read')) return;
            const snapshot = await runtimeSnapshot(pool, playerId);
            return json(response, 200, snapshot);
        }
        if (route === 'POST /v1/runtime/command') {
            const body = await readBody(request);
            if (rateLimited(response, playerId, runtimeRateBucket(body.command))) return;
            const result = await runtimeCommand(pool, playerId, body, developerGrantPlayer);
            return json(response, 200, result);
        }
        if (route === 'POST /v1/profile' || route === 'POST /v1/character-state') {
            if (rateLimited(response, playerId, 'write')) return;
            const body = await readBody(request);
            if (route === 'POST /v1/profile') return json(response, 201, await createProfile(body));
            return json(response, 200, await saveCharacterState(body));
        }
        if (route === 'GET /v1/character-state') {
            if (rateLimited(response, playerId, 'read')) return;
            const { rows: [player] } = await pool.query('SELECT * FROM game.players WHERE id = $1', [playerId]);
            return json(response, 200, playerState(player));
        }
        throw new ApiError(404, 'NOT_FOUND');
    } catch (error) {
        if (!(error instanceof ApiError)) console.error('Request failed:', error.code ?? error.name);
        json(response, error instanceof ApiError ? error.status : 500, { ok: false, code: error instanceof ApiError ? error.code : 'INTERNAL_ERROR' });
    }
});

server.listen(port, '127.0.0.1', () => console.log(`Dragon Breeder development API listening on 127.0.0.1:${server.address().port}`));
process.on('SIGTERM', () => server.close(() => pool.end()));
