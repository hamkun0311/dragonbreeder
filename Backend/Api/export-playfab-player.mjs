import { writeFile } from 'node:fs/promises';
import { isDeepStrictEqual } from 'node:util';

const [title, playFabId, destination, extra] = process.argv.slice(2);
const secret = process.env.PLAYFAB_EXPORT_SECRET;
const identifier = /^[A-Za-z0-9]{1,64}$/;
if (!identifier.test(title ?? '') || !identifier.test(playFabId ?? '') || !destination || extra || !secret) {
    throw new Error('Set PLAYFAB_EXPORT_SECRET and run: node export-playfab-player.mjs TITLE_ID PLAYER_ID snapshot.json');
}

async function playFab(method, body) {
    const response = await fetch(`https://${title}.playfabapi.com/Server/${method}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'X-SecretKey': secret },
        body: JSON.stringify({ PlayFabId: playFabId, ...body }),
        signal: AbortSignal.timeout(20000),
    });
    if (!response.ok) throw new Error(`${method} failed with HTTP ${response.status}`);
    return (await response.json()).data;
}

function values(records) {
    if (!records || typeof records !== 'object' || Array.isArray(records)) throw new Error('Missing player data records');
    return Object.fromEntries(Object.entries(records).map(([key, row]) => [key, { Value: row.Value }]));
}

async function capture() {
    const combined = await playFab('GetPlayerCombinedInfo', { InfoRequestParameters: {
        GetUserAccountInfo: true, GetUserReadOnlyData: true, GetUserVirtualCurrency: true, GetUserInventory: true,
    } });
    if (combined?.PlayFabId !== playFabId) throw new Error('PlayFab returned an unexpected player');
    const { AccountInfo, UserReadOnlyData, UserVirtualCurrency, UserInventory } = combined.InfoResultPayload;
    const internal = await playFab('GetUserInternalData');
    return {
        playFabId,
        combined: { PlayFabId: playFabId, InfoResultPayload: {
            AccountInfo: { PlayFabId: AccountInfo?.PlayFabId, TitleInfo: { DisplayName: AccountInfo?.TitleInfo?.DisplayName } },
            UserReadOnlyData: values(UserReadOnlyData), UserVirtualCurrency,
            // A non-empty legacy inventory needs explicit mapping before it can be staged.
            UserInventory: UserInventory?.map(item => ({ ItemId: item.ItemId, ItemInstanceId: item.ItemInstanceId })),
        } },
        internal: { Data: values(internal?.Data) },
    };
}

const first = await capture();
const second = await capture();
if (!isDeepStrictEqual(first, second)) throw new Error('The source changed during export; request a new snapshot in a quiet window');
await writeFile(destination, JSON.stringify(second), { flag: 'wx', mode: 0o600 });
console.log('PlayFab snapshot written');
