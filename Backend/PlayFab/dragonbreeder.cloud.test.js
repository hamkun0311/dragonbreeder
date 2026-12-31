const assert = require("assert");
const fs = require("fs");
const path = require("path");
const vm = require("vm");
const Buffer = require("buffer").Buffer;

function createHarness(scriptFile = "dragonbreeder.cloud.js") {
    const state = {
        readOnly: {}, internal: {}, title: {}, currency: { GD: 0, RB: 0 },
        currencyCalls: 0, failNextReadOnlyWrite: false,
        failAfterCurrencyWrite: false, failNextDeveloperReceiptWrite: false
    };
    const records = (source, keys) => {
        const result = {};
        for (const key of keys || Object.keys(source)) {
            if (Object.prototype.hasOwnProperty.call(source, key)) result[key] = { Value: source[key] };
        }
        return { Data: result };
    };
    const server = {
        GetUserReadOnlyData: request => records(state.readOnly, request.Keys),
        GetUserInternalData: request => records(state.internal, request.Keys),
        UpdateUserReadOnlyData: request => {
            if (state.failNextReadOnlyWrite) {
                state.failNextReadOnlyWrite = false;
                throw Error("SIMULATED_READ_ONLY_FAILURE");
            }
            Object.assign(state.readOnly, request.Data);
            return { DataVersion: 1 };
        },
        UpdateUserInternalData: request => {
            // This title validates every internal-data value as a JSON document.
            // A truncated fragment of a larger JSON string must be rejected.
            for (const [key, value] of Object.entries(request.Data)) {
                assert.doesNotThrow(() => JSON.parse(value), key + " must be valid JSON");
                if (key.startsWith("DB_TransactionPayload_"))
                    assert.ok(Buffer.byteLength(value, "utf8") <= 6000, key + " exceeds the payload part budget");
            }
            if (state.failNextDeveloperReceiptWrite && Object.keys(request.Data).some(key => key.startsWith("DB_DeveloperGrant_"))) {
                state.failNextDeveloperReceiptWrite = false;
                throw Error("SIMULATED_DEVELOPER_RECEIPT_FAILURE");
            }
            Object.assign(state.internal, request.Data);
            return { DataVersion: 1 };
        },
        GetUserInventory: () => ({ VirtualCurrency: { ...state.currency } }),
        AddUserVirtualCurrency: request => {
            state.currencyCalls++;
            state.currency[request.VirtualCurrency] += request.Amount;
            if (state.failAfterCurrencyWrite) {
                state.failAfterCurrencyWrite = false;
                throw Error("SIMULATED_CURRENCY_RESPONSE_LOSS");
            }
            return { Balance: state.currency[request.VirtualCurrency] };
        },
        SubtractUserVirtualCurrency: request => {
            state.currencyCalls++;
            state.currency[request.VirtualCurrency] -= request.Amount;
            if (state.failAfterCurrencyWrite) {
                state.failAfterCurrencyWrite = false;
                throw Error("SIMULATED_CURRENCY_RESPONSE_LOSS");
            }
            return { Balance: state.currency[request.VirtualCurrency] };
        },
        GetUserAccountInfo: () => ({ UserInfo: { TitleInfo: { DisplayName: "테스터#12345" } } }),
        GetTitleData: request => ({ Data: Object.fromEntries(
            (request.Keys || Object.keys(state.title)).filter(key => key in state.title)
                .map(key => [key, state.title[key]])) })
    };
    const context = {
        server, handlers: {}, currentPlayerId: "TESTPLAYER",
        log: { error: () => {} }, Date, JSON, Math, Number, String, Array, Object,
        isFinite
    };
    vm.createContext(context);
    vm.runInContext(fs.readFileSync(path.join(__dirname, scriptFile), "utf8"), context);
    return { state, context, call: (name, args) => JSON.parse(context.handlers[name](args)) };
}

const harness = createHarness();
function developerHarness() {
    const h = createHarness();
    h.state.title.DB_DeveloperInventory_v1 = JSON.stringify({ enabled: true, allowedPlayFabIds: ["TESTPLAYER"], maxItemsPerRequest: 500 });
    h.state.readOnly.DB_Profile_v1 = JSON.stringify({ schemaVersion: 1, activeClassId: "warrior" });
    h.state.readOnly.DB_Resources_v1 = JSON.stringify({ schemaVersion: 1, eggs: [], minerals: [
        { grade: "A", resourceId: "", quantity: 9 }, { grade: "A", resourceId: "special-ore", quantity: 4 }
    ], scrollFragments: [], customField: "keep" });
    h.state.readOnly.DB_Progress_v1 = JSON.stringify({ schemaVersion: 1, codex: ["ice_baby"], pity: [{ system: "enhance", grade: "D", failures: 3 }], research: [] });
    h.state.readOnly.DB_Equipment_000 = JSON.stringify({ schemaVersion: 1, items: [{ instanceId: "owned-equipment", custom: "keep" }], customPageField: "keep" });
    h.state.readOnly.DB_Dragons_000 = JSON.stringify({ schemaVersion: 1, items: [{ instanceId: "owned-dragon", custom: "keep" }] });
    h.state.readOnly.DB_Loadout_v1 = JSON.stringify({ schemaVersion: 1, entries: [{ classId: "warrior", equipmentIds: ["owned-equipment"], dragonIds: ["owned-dragon"] }] });
    h.state.currency = { GD: 135, RB: 17 };
    return h;
}
const developerEntries = [
    { kind: "equipment", itemId: "EQ_HELMET_S", grade: "S", quantity: 2, enhancementLevel: 7, optionCount: 8, optionValue: 12 },
    { kind: "dragon", itemId: "fire", grade: "S", quantity: 1, level: 75, skillCount: 11, investedGold: 333 },
    { kind: "egg", grade: "D", quantity: 3 },
    { kind: "mineral", grade: "A", quantity: 7 },
    { kind: "fragment", itemId: "book_cooldown", grade: "D", quantity: 2 }
];
{
    const h = developerHarness(), args = { requestId: "developer_grant_0001", entries: developerEntries };
    const result = h.call("DB_GrantDeveloperInventory", args);
    assert.strictEqual(result.ok, true);
    const equipment = JSON.parse(h.state.readOnly.DB_Equipment_000);
    assert.strictEqual(equipment.customPageField, "keep");
    assert.strictEqual(equipment.items[0].custom, "keep");
    assert.strictEqual(equipment.items.length, 3);
    assert.strictEqual(equipment.items[1].itemType, "Helmet");
    assert.strictEqual(equipment.items[1].enhancementLevel, "7");
    assert.strictEqual(equipment.items[1].options.length, 8);
    assert.strictEqual(equipment.items[1].options[0].id, "CRIT_DAMAGE");
    assert.strictEqual(new Set(equipment.items.map(i => i.instanceId)).size, 3);
    const dragons = JSON.parse(h.state.readOnly.DB_Dragons_000);
    assert.strictEqual(dragons.items.length, 2);
    assert.strictEqual(dragons.items[1].skillIds.length, 11);
    assert.strictEqual(dragons.items[1].skillIds[0], "FIRE_BASIC");
    assert.strictEqual(dragons.items[1].level, "75");
    const resources = JSON.parse(h.state.readOnly.DB_Resources_v1);
    assert.strictEqual(resources.eggs[0].quantity, 3);
    assert.strictEqual(resources.minerals[0].quantity, 16);
    assert.strictEqual(resources.minerals[1].quantity, 4);
    assert.strictEqual(resources.scrollFragments[0].quantity, 2);
    assert.strictEqual(resources.customField, "keep");
    const progress = JSON.parse(h.state.readOnly.DB_Progress_v1);
    assert.deepStrictEqual(progress.codex, ["ice_baby", "fire_adult"]);
    assert.strictEqual(progress.pity[0].failures, 3);
    assert.deepStrictEqual(h.state.currency, { GD: 135, RB: 17 });
    assert.strictEqual(h.state.currencyCalls, 0);
    const before = JSON.stringify(h.state.readOnly);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", args).reloadRequired, true);
    assert.strictEqual(JSON.stringify(h.state.readOnly), before);
    const transaction = JSON.parse(h.state.internal.DB_Transaction_v1); transaction.recent = [];
    h.state.internal.DB_Transaction_v1 = JSON.stringify(transaction);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", args).reloadRequired, true);
    assert.strictEqual(JSON.stringify(h.state.readOnly), before);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", { ...args, entries: [{ kind: "mineral", grade: "D", quantity: 9 }] }).code, "REQUEST_ID_REUSED");
    h.state.title.DB_DeveloperInventory_v1 = JSON.stringify({ enabled: false });
    delete h.context.DB_DEVELOPER_CATALOG.equipment.EQ_HELMET_S;
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", args).reloadRequired, true);
    assert.strictEqual(JSON.stringify(h.state.readOnly), before);
}
for (const config of [null, { enabled: false, allowedPlayFabIds: ["TESTPLAYER"] }, { enabled: true, allowedPlayFabIds: ["ANOTHER_PLAYER"] }]) {
    const h = developerHarness(); h.state.title.DB_DeveloperInventory_v1 = JSON.stringify(config);
    const before = JSON.stringify(h.state);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", { requestId: "denied_grant_0001", entries: developerEntries }).ok, false);
    assert.strictEqual(JSON.stringify(h.state), before);
}
for (const invalid of [
    { kind: "equipment", itemId: "not-an-item", grade: "D", quantity: 1 },
    { kind: "equipment", itemId: "EQ_HELMET_D", grade: "D", quantity: 1, optionValue: 21 },
    { kind: "equipment", itemId: "EQ_HELMET_D", grade: "D", quantity: 1, optionCount: 8 },
    { kind: "dragon", itemId: "fire", grade: "D", quantity: 1, level: 16 },
    { kind: "fragment", itemId: "book_cooldown", grade: "S", quantity: 1 },
    { kind: "mineral", grade: "D", quantity: 0 },
    { kind: "mineral", grade: "D", quantity: 1.5 },
    { kind: "currency", grade: "D", quantity: 1 }
]) {
    const h = developerHarness(), before = JSON.stringify(h.state.readOnly);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", { requestId: "invalid_grant_0001", entries: [developerEntries[0], invalid] }).ok, false);
    assert.strictEqual(JSON.stringify(h.state.readOnly), before);
}
for (const fault of ["failNextReadOnlyWrite", "failNextDeveloperReceiptWrite"]) {
    const h = developerHarness(); h.state[fault] = true;
    const args = { requestId: "recover_developer_0001", entries: developerEntries };
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", args).ok, false);
    h.state.title.DB_DeveloperInventory_v1 = JSON.stringify({ enabled: false });
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", args).ok, true);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", args).reloadRequired, true);
    assert.strictEqual(JSON.parse(h.state.readOnly.DB_Equipment_000).items.length, 3);
    assert.strictEqual(JSON.parse(h.state.readOnly.DB_Resources_v1).minerals[0].quantity, 16);
    assert.strictEqual(h.state.currencyCalls, 0);
}
{
    const h = developerHarness();
    h.state.readOnly.DB_Resources_v1 = JSON.stringify({ schemaVersion: 1, eggs: [{ grade: "D", quantity: 498 }], minerals: [], scrollFragments: [] });
    const before = JSON.stringify(h.state.readOnly);
    assert.strictEqual(h.call("DB_GrantDeveloperInventory", { requestId: "capacity_dev_0001", entries: [{ kind: "egg", grade: "D", quantity: 2 }] }).code, "INVENTORY_CAPACITY_EXCEEDED");
    assert.strictEqual(JSON.stringify(h.state.readOnly), before);
}
{
    const h = developerHarness();
    const result = h.call("DB_GrantDeveloperInventory", { requestId: "paged_developer_0001", entries: [{ ...developerEntries[0], quantity: 250 }] });
    assert.strictEqual(result.ok, true);
    const pages = Object.entries(h.state.readOnly).filter(([key]) => /^DB_Equipment_\d{3}$/.test(key));
    assert.ok(pages.length > 1);
    assert.ok(pages.every(([,json]) => Buffer.byteLength(json, "utf8") <= 8192));
    const ids = pages.flatMap(([,json]) => JSON.parse(json).items.map(i => i.instanceId));
    assert.strictEqual(ids.length, 251);
    assert.strictEqual(new Set(ids).size, 251);
}
console.log("Developer inventory tests passed: authorization, append-only grants, durable retry receipts, recovery, capacity, paging and currency preservation");
{
    const rules = createHarness();
    assert.strictEqual(rules.call("DB_LocalStateRules", {}).ok, true);
    assert.strictEqual(JSON.parse(rules.call("DB_LocalStateRules", {}).message).schemaVersion, 1);
    assert.strictEqual(JSON.parse(rules.call("DB_LocalStateRules", {}).message).localCapabilities.nestJobs, true);
    rules.state.title.DB_Master_v1 = JSON.stringify({ schemaVersion: 2 });
    assert.strictEqual(rules.call("DB_LocalStateRules", {}).code, "MASTER_SCHEMA_UNSUPPORTED");
}
{
    const local = createHarness();
    const key = "DB_Equipment_000";
    const before = JSON.stringify({ schemaVersion: 1, items: [] });
    local.state.readOnly[key] = before;
    local.state.currency.GD = 100;
    const save = { requestId: "local_save_00001", expectedGold: 100, gold: 80,
        documents: [{ key, before, json: JSON.stringify({ schemaVersion: 1, items: [{ instanceId: "local_equipment", itemType: "Sword", equipmentSlot: "Weapon", grade: "D" }] }) }] };
    local.state.failNextReadOnlyWrite = true;
    assert.strictEqual(local.call("DB_CommitLocalState", save).ok, false);
    assert.strictEqual(local.state.currency.GD, 80);
    assert.strictEqual(local.call("DB_CommitLocalState", save).ok, true);
    assert.strictEqual(local.state.currencyCalls, 1);
    assert.strictEqual(local.call("DB_CommitLocalState", save).ok, true);
    assert.strictEqual(local.state.currencyCalls, 1);
    assert.strictEqual(local.call("DB_CommitLocalState", { ...save, requestId: "local_save_00002" }).code, "LOCAL_STATE_CONFLICT");
    assert.strictEqual(local.call("DB_CommitLocalState", { ...save, requestId: "local_save_00003", documents: [{ key: "DB_Profile_v1", before: null, json: "{}" }] }).code, "INVALID_LOCAL_DOCUMENT");
}
const createArgs = { requestId: "create_00000001", classId: "warrior" };
{
    const nest = createHarness();
    nest.state.currency.GD = 1000;
    const pending = JSON.stringify({ schemaVersion: 1, jobs: [{ id: "nest-job", kind: "Hatching", completedAtUtc: 1900000000, reward: { instanceId: "nest-dragon", speciesId: "fire", grade: "D", level: "1" } }] });
    const start = { requestId: "nest_start_00001", expectedGold: 1000, gold: 900,
        documents: [{ key: "DB_Nest_v1", before: null, json: pending }] };
    assert.strictEqual(nest.call("DB_CommitLocalState", start).ok, true);
    assert.strictEqual(nest.call("DB_CommitLocalState", start).ok, true);
    assert.strictEqual(nest.state.currencyCalls, 1);
    const claimed = JSON.stringify({ schemaVersion: 1, jobs: [] });
    const claim = { requestId: "nest_claim_00001", expectedGold: 900, gold: 900, documents: [
        { key: "DB_Nest_v1", before: pending, json: claimed },
        { key: "DB_Dragons_000", before: null, json: JSON.stringify({ schemaVersion: 1, items: [{ instanceId: "nest-dragon", speciesId: "fire", grade: "D", level: "1" }] }) }
    ] };
    nest.state.failNextReadOnlyWrite = true;
    assert.strictEqual(nest.call("DB_CommitLocalState", claim).ok, false);
    assert.strictEqual(nest.call("DB_CommitLocalState", claim).ok, true);
    assert.strictEqual(nest.call("DB_CommitLocalState", claim).ok, true);
    assert.strictEqual(JSON.parse(nest.state.readOnly.DB_Nest_v1).jobs.length, 0);
    assert.strictEqual(JSON.parse(nest.state.readOnly.DB_Dragons_000).items.length, 1);
    assert.strictEqual(nest.call("DB_CommitLocalState", { ...start, requestId: "nest_stale_00001" }).code, "LOCAL_STATE_CONFLICT");
}
const created = harness.call("DB_CreateProfile", createArgs);
assert.strictEqual(created.ok, true);
assert.strictEqual(created.changes.length, 7);
const dragonPage = JSON.parse(harness.state.readOnly.DB_Dragons_000);
assert.strictEqual(dragonPage.items.length, 1);
assert.strictEqual(dragonPage.items[0].speciesId, "fire");
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Loadout_v1).entries[0].dragonIds[0],
    dragonPage.items[0].instanceId);
assert.strictEqual(harness.call("DB_CreateProfile", createArgs).reloadRequired, true);
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Dragons_000).items.length, 1);
assert.strictEqual(harness.call("DB_CreateProfile",
    { requestId: "create_00000002", classId: "archer" }).code, "PROFILE_EXISTS");

harness.state.readOnly.DB_Equipment_000 = JSON.stringify({ schemaVersion: 1, items: [
    { instanceId: "equipment_00000001", itemType: "sword", equipmentSlot: "weapon",
      grade: "D", enhancementLevel: "0", options: [{ id: "test", value: "1" }], locked: false }
] });
const lockArgs = {
    requestId: "lock_00000001", pageKey: "DB_Equipment_000",
    instanceId: "equipment_00000001", locked: true
};
assert.strictEqual(harness.call("DB_SetEquipmentLocked", lockArgs).code,
    "EQUIPMENT_LOCK_UPDATED");
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Equipment_000).items[0].locked, true);
assert.strictEqual(harness.call("DB_SetEquipmentLocked", lockArgs).reloadRequired, true);
assert.strictEqual(harness.call("DB_SetEquipmentLocked", {
    ...lockArgs, requestId: "lock_00000002", locked: false
}).ok, true);
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Equipment_000).items[0].locked, false);
assert.strictEqual(harness.call("DB_SetEquipmentLocked", {
    ...lockArgs, requestId: "lock_00000003", instanceId: "missing_equipment"
}).code, "EQUIPMENT_NOT_FOUND");
assert.strictEqual(harness.call("DB_SetEquipmentLocked", {
    ...lockArgs, requestId: "lock_00000004", locked: "true"
}).code, "INVALID_EQUIPMENT");

const equipSlot = {
    requestId: "loadout_00000001", kind: "equipment", slotIndex: 0,
    pageKey: "DB_Equipment_000", instanceId: "equipment_00000001"
};
assert.strictEqual(harness.call("DB_SetLoadoutSlot", equipSlot).code, "LOADOUT_UPDATED");
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Loadout_v1).entries[0].equipmentIds[0],
    equipSlot.instanceId);
assert.strictEqual(harness.call("DB_SetLoadoutSlot", equipSlot).reloadRequired, true);
assert.strictEqual(harness.call("DB_SetLoadoutSlot", {
    ...equipSlot, requestId: "loadout_00000002", slotIndex: 1
}).code, "SLOT_MISMATCH");
assert.strictEqual(harness.call("DB_SetLoadoutSlot", {
    ...equipSlot, requestId: "loadout_00000003", instanceId: null, pageKey: null
}).code, "LOADOUT_UPDATED");
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Loadout_v1).entries[0].equipmentIds[0], null);
const dragonId = dragonPage.items[0].instanceId;
assert.strictEqual(harness.call("DB_SetLoadoutSlot", {
    requestId: "loadout_00000004", kind: "dragon", slotIndex: 1,
    pageKey: "DB_Dragons_000", instanceId: dragonId
}).code, "ALREADY_EQUIPPED");
assert.strictEqual(harness.call("DB_SetLoadoutSlot", {
    requestId: "loadout_00000005", kind: "dragon", slotIndex: 0, instanceId: null
}).code, "LOADOUT_UPDATED");
assert.strictEqual(harness.call("DB_SetLoadoutSlot", {
    requestId: "loadout_00000006", kind: "dragon", slotIndex: 1,
    pageKey: "DB_Dragons_000", instanceId: dragonId
}).code, "LOADOUT_UPDATED");
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Loadout_v1).entries[0].dragonIds[1], dragonId);

// Seeded equipment must resolve to the same type, slot and grade as Equipment_Master.csv.
const masterRows = fs.readFileSync(path.join(__dirname, "../../Data/Equipment_Master.csv"), "utf8")
    .trim().split(/\r?\n/).slice(1).map(line => line.split(","));
const archerSeed = JSON.parse(fs.readFileSync(path.join(__dirname,
    "Fixtures/archer_inventory_seed.json"), "utf8"));
for (const item of archerSeed.items) {
    const row = masterRows.find(columns => columns[2] === item.grade &&
        columns[4] === item.equipmentSlot && columns[5] === item.itemType &&
        (columns[6] === "All" || columns[6].split("|").includes("Archer")));
    assert(row, `No Equipment_Master.csv row for ${item.itemType} ${item.grade}`);
    assert(row[7], `Missing iconId for ${item.itemType} ${item.grade}`);
}

const batchHarness = createHarness();
assert.strictEqual(batchHarness.call("DB_CreateProfile",
    { requestId: "batch_create_0001", classId: "archer" }).ok, true);
const legacySeed = JSON.parse(JSON.stringify(archerSeed));
legacySeed.items[0].itemType = "helmet";
legacySeed.items[0].equipmentSlot = "head";
legacySeed.items[3].itemType = "arrows";
legacySeed.items[3].equipmentSlot = "offhand";
batchHarness.state.readOnly.DB_Equipment_000 = JSON.stringify(legacySeed);
const originalLoadout = JSON.parse(batchHarness.state.readOnly.DB_Loadout_v1).entries[0];
const batchArgs = {
    requestId: "batch_equip_0001",
    // Unity JsonUtility reads null array elements as empty strings.
    expectedEquipmentIds: originalLoadout.equipmentIds.map(id => id || ""),
    expectedDragonIds: originalLoadout.dragonIds.map(id => id || ""),
    changes: [
        { kind: "equipment", slotIndex: 1, pageKey: "DB_Equipment_000",
            instanceId: legacySeed.items[0].instanceId },
        { kind: "equipment", slotIndex: 0, pageKey: "DB_Equipment_000",
            instanceId: legacySeed.items[2].instanceId },
        { kind: "equipment", slotIndex: 7, pageKey: "DB_Equipment_000",
            instanceId: legacySeed.items[3].instanceId },
        { kind: "dragon", slotIndex: 0, instanceId: null, pageKey: null },
        { kind: "dragon", slotIndex: 1, pageKey: "DB_Dragons_000",
            instanceId: originalLoadout.dragonIds[0] }
    ]
};
const invalidBatch = JSON.parse(JSON.stringify(batchArgs));
invalidBatch.requestId = "batch_invalid_0001";
invalidBatch.changes[1].slotIndex = 4;
assert.strictEqual(batchHarness.call("DB_SetLoadoutSlots", invalidBatch).code,
    "SLOT_MISMATCH");
assert.strictEqual(batchHarness.state.readOnly.DB_Loadout_v1.includes(legacySeed.items[0].instanceId), false);
const batchResult = batchHarness.call("DB_SetLoadoutSlots", batchArgs);
assert.strictEqual(batchResult.code, "LOADOUT_UPDATED");
assert(batchResult.changes.some(change => change.key === "DB_Equipment_000"));
assert(batchResult.changes.some(change => change.key === "DB_Loadout_v1"));
const batchLoadout = JSON.parse(batchHarness.state.readOnly.DB_Loadout_v1).entries[0];
assert.strictEqual(batchLoadout.equipmentIds[1], legacySeed.items[0].instanceId);
assert.strictEqual(batchLoadout.equipmentIds[7], legacySeed.items[3].instanceId);
assert.strictEqual(batchLoadout.dragonIds[0], null);
assert.strictEqual(batchLoadout.dragonIds[1], originalLoadout.dragonIds[0]);
const migrated = JSON.parse(batchHarness.state.readOnly.DB_Equipment_000).items;
assert.strictEqual(migrated[0].equipmentSlot, "Helmet");
assert.strictEqual(migrated[0].itemType, "Helmet");
assert.strictEqual(migrated[3].itemType, "Arrow");
assert.strictEqual(migrated[3].equipmentSlot, "Offhand");
assert.strictEqual(batchHarness.call("DB_SetLoadoutSlots", batchArgs).reloadRequired, true);
assert.strictEqual(batchHarness.call("DB_SetLoadoutSlots", {
    ...batchArgs, requestId: "batch_conflict_0001"
}).code, "LOADOUT_CONFLICT");
const duplicateBatch = {
    requestId: "batch_duplicate_0001",
    expectedEquipmentIds: [...batchLoadout.equipmentIds],
    expectedDragonIds: [...batchLoadout.dragonIds],
    changes: [
        { kind: "equipment", slotIndex: 0, pageKey: "DB_Equipment_000",
            instanceId: legacySeed.items[0].instanceId }
    ]
};
assert.strictEqual(batchHarness.call("DB_SetLoadoutSlots", duplicateBatch).code,
    "SLOT_MISMATCH");
const duplicateDragon = {
    requestId: "batch_duplicate_0002",
    expectedEquipmentIds: [...batchLoadout.equipmentIds],
    expectedDragonIds: [...batchLoadout.dragonIds],
    changes: [{ kind: "dragon", slotIndex: 0, pageKey: "DB_Dragons_000",
        instanceId: batchLoadout.dragonIds[1] }]
};
assert.strictEqual(batchHarness.call("DB_SetLoadoutSlots", duplicateDragon).code,
    "ALREADY_EQUIPPED");

harness.state.readOnly.DB_Resources_v1 = JSON.stringify({ schemaVersion: 1, eggs: [],
    minerals: [{ grade: "D", quantity: 2 }], scrollFragments: [] });
harness.state.currency.GD = 10;
const enhanceArgs = {
    requestId: "enhance_00000001", pageKey: "DB_Equipment_000", instanceId: "equipment_00000001"
};
assert.strictEqual(harness.call("DB_EnhanceEquipmentChunk", enhanceArgs).code, "MASTER_DATA_MISSING");
assert.strictEqual(harness.state.currency.GD, 10);
harness.state.title.DB_Master_v1 = JSON.stringify({ schemaVersion: 1,
    enhancementGold: { D: { base: 1, perLevel: 0 } } });
harness.state.failNextReadOnlyWrite = true;
assert.strictEqual(harness.call("DB_EnhanceEquipmentChunk", enhanceArgs).code,
    "SIMULATED_READ_ONLY_FAILURE");
assert.strictEqual(harness.state.currency.GD, 8);
assert.strictEqual(harness.state.currencyCalls, 1);
assert.strictEqual(harness.call("DB_EnhanceEquipmentChunk",
    { requestId: "enhance_00000002", pageKey: "DB_Equipment_000",
      instanceId: "equipment_00000001" }).code, "TRANSACTION_PENDING");
const resumed = harness.call("DB_EnhanceEquipmentChunk", enhanceArgs);
assert.strictEqual(resumed.ok, true);
assert.strictEqual(resumed.attempted, 2);
assert.strictEqual(resumed.succeeded, 2);
assert.strictEqual(harness.state.currencyCalls, 1);
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Equipment_000).items[0].enhancementLevel, "2");
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Resources_v1).minerals[0].quantity, 0);
assert.strictEqual(harness.call("DB_EnhanceEquipmentChunk", enhanceArgs).reloadRequired, true);
assert.strictEqual(harness.state.currencyCalls, 1);

// A lost VC API response must not cause the retry to spend the same GD twice.
const resourcesAfterFirst = JSON.parse(harness.state.readOnly.DB_Resources_v1);
resourcesAfterFirst.minerals[0].quantity = 1;
harness.state.readOnly.DB_Resources_v1 = JSON.stringify(resourcesAfterFirst);
harness.state.currency.GD = 10;
harness.state.failAfterCurrencyWrite = true;
const lostResponseArgs = {
    requestId: "enhance_00000003", pageKey: "DB_Equipment_000",
    instanceId: "equipment_00000001"
};
assert.strictEqual(harness.call("DB_EnhanceEquipmentChunk", lostResponseArgs).code,
    "SIMULATED_CURRENCY_RESPONSE_LOSS");
assert.strictEqual(harness.state.currency.GD, 9);
assert.strictEqual(harness.call("DB_RecoverPending").ok, true);
assert.strictEqual(harness.state.currency.GD, 9);
assert.strictEqual(harness.state.currencyCalls, 2);
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Resources_v1).minerals[0].quantity, 0);

const manualResources = JSON.parse(harness.state.readOnly.DB_Resources_v1);
manualResources.minerals[0].quantity = 2;
harness.state.readOnly.DB_Resources_v1 = JSON.stringify(manualResources);
harness.state.currency.GD = 10;
const manual = harness.call("DB_EnhanceEquipmentSingle", {
    requestId: "enhance_manual_0004", pageKey: "DB_Equipment_000",
    instanceId: "equipment_00000001"
});
assert.strictEqual(manual.ok, true);
assert.strictEqual(manual.attempted, 1);
assert.strictEqual(JSON.parse(harness.state.readOnly.DB_Resources_v1).minerals[0].quantity, 1);
assert.strictEqual(harness.call("DB_EnhanceEquipmentChunk", {
    requestId: "enhance_invalid_0005", pageKey: "DB_Equipment_000",
    instanceId: "equipment_00000001", maxAttempts: 501
}).code, "INVALID_ATTEMPTS");

harness.state.currency.GD = 2147483647;
assert.strictEqual(harness.context.dbExecute("overflow_00000001", {}, "GD", 1,
    { ok: true, code: "TEST" }).code, "CURRENCY_OUT_OF_RANGE");
assert.strictEqual(harness.state.currency.GD, 2147483647);

console.log("CloudScript tests passed: initial grant, idempotency, recovery, enhancement, currency cap, equipment lock, loadout slots");

// Detailed batch outcomes survive interrupted writes and duplicate requests.
assert.strictEqual(resumed.attemptResults.length, 2);
assert.deepStrictEqual(resumed.attemptResults.map(r => r.afterLevel), [1, 2]);
assert.deepStrictEqual(resumed.attemptResults.map(r => r.goldSpent), [1, 1]);
assert.strictEqual(manual.attemptResults.length, 1);

function growthHarness() {
    const h = createHarness();
    h.call("DB_CreateProfile", { requestId: "growth_profile_01", classId: "warrior" });
    const page = JSON.parse(h.state.readOnly.DB_Dragons_000);
    const id = page.items[0].instanceId;
    const loadout = JSON.parse(h.state.readOnly.DB_Loadout_v1);
    loadout.entries[0].dragonIds[0] = null;
    h.state.readOnly.DB_Loadout_v1 = JSON.stringify(loadout);
    h.state.title.DB_Master_v1 = JSON.stringify({ schemaVersion: 1, dragonGrowth: {
        D: { base: 10, perLevel: 5, maxLevel: 4, materialKind: "mineral",
             materialGrade: "D", materialResourceId: "ore", materialPerAttempt: 2 }
    }});
    h.state.readOnly.DB_Resources_v1 = JSON.stringify({ schemaVersion: 1, eggs: [], minerals: [
        { grade: "D", resourceId: "ore", quantity: 1 },
        { grade: "D", resourceId: "ore", quantity: 5 },
        { grade: "D", resourceId: "unrelated", quantity: 100 }
    ]});
    h.state.currency.GD = 1000;
    const ruleKey = h.call("DB_PreviewDragonGrowth", { pageKey: "DB_Dragons_000", instanceId: id }).growthPlan.ruleKey;
    return { h, args: { requestId: "growth_batch_0001", pageKey: "DB_Dragons_000", instanceId: id, expectedLevel: 1, expectedRuleKey: ruleKey, maxAttempts: 500 } };
}
{
    const {h, args} = growthHarness();
    const quote = h.call("DB_PreviewDragonGrowth", args);
    assert.strictEqual(quote.ok, true);
    assert.strictEqual(quote.growthPlan.maxAttempts, 3);
    assert.strictEqual(quote.growthPlan.totalGoldCost, 60);
    assert.strictEqual(h.state.currency.GD, 1000);
    const result = h.call("DB_GrowDragonBatch", args);
    assert.strictEqual(result.attempted, 3);
    assert.strictEqual(result.stoppedBy, "MAX_LEVEL");
    assert.deepStrictEqual(result.attemptResults.map(r => r.afterLevel), [2, 3, 4]);
    assert.deepStrictEqual(result.attemptResults.map(r => r.goldSpent), [15, 20, 25]);
    assert.strictEqual(h.state.currency.GD, 940);
    const stock = JSON.parse(h.state.readOnly.DB_Resources_v1).minerals;
    assert.deepStrictEqual(stock.map(s => s.quantity), [0, 0, 100]);
    const dragon = JSON.parse(h.state.readOnly.DB_Dragons_000).items[0];
    assert.strictEqual(dragon.level, "4");
    assert.strictEqual(dragon.investedGold, "60");
    const duplicate = h.call("DB_GrowDragonBatch", args);
    assert.strictEqual(duplicate.reloadRequired, true);
    assert.deepStrictEqual(duplicate.attemptResults, result.attemptResults);
    assert.strictEqual(h.state.currencyCalls, 1);
    assert.strictEqual(h.call("DB_PreviewDragonGrowth", args).growthPlan.maxAttempts, 0);
}
{
    const {h, args} = growthHarness();
    h.state.currency.GD = 35;
    assert.strictEqual(h.call("DB_PreviewDragonGrowth", args).growthPlan.maxAttempts, 2);
    const result = h.call("DB_GrowDragonBatch", args);
    assert.strictEqual(result.attempted, 2);
    assert.strictEqual(h.state.currency.GD, 0);
}
{
    const {h, args} = growthHarness();
    assert.strictEqual(h.call("DB_GrowDragonBatch", {...args, expectedLevel: 2}).code, "GROWTH_CONFLICT");
    assert.strictEqual(h.call("DB_GrowDragonBatch", {...args, maxAttempts: 501}).code, "INVALID_ATTEMPTS");
    assert.strictEqual(h.state.currencyCalls, 0);
    h.state.title.DB_Master_v1 = JSON.stringify({schemaVersion: 1});
    assert.strictEqual(h.call("DB_PreviewDragonGrowth", args).code, "MASTER_DATA_MISSING");
}
for (const failure of ["failNextReadOnlyWrite", "failAfterCurrencyWrite"]) {
    const {h, args} = growthHarness();
    h.state[failure] = true;
    assert.strictEqual(h.call("DB_GrowDragonBatch", args).ok, false);
    const recovered = h.call("DB_GrowDragonBatch", args);
    assert.strictEqual(recovered.ok, true);
    assert.strictEqual(recovered.attemptResults.length, 3);
    assert.strictEqual(h.state.currency.GD, 940);
    assert.strictEqual(h.state.currencyCalls, 1);
    assert.strictEqual(JSON.parse(h.state.readOnly.DB_Dragons_000).items[0].level, "4");
}
console.log("Batch tests passed: round results, growth quotes, caps, costs, grouped materials, idempotency and recovery");

{
    const h = createHarness();
    h.call("DB_CreateProfile", { requestId: "batch500_profile", classId: "warrior" });
    h.state.readOnly.DB_Equipment_000 = JSON.stringify({schemaVersion: 1, items: [
        {instanceId: "batch500_equipment", grade: "S", enhancementLevel: "0", locked: false, options: [{id: "attack", value: "1"}]}
    ]});
    h.state.readOnly.DB_Resources_v1 = JSON.stringify({schemaVersion: 1, minerals: [{grade: "S", quantity: 600}]});
    h.state.title.DB_Master_v1 = JSON.stringify({schemaVersion: 1, enhancementGold: {S: {base: 1, perLevel: 0}}});
    h.state.currency.GD = 1000;
    h.context.ENHANCE_BASE_CHANCE[4] = 0;
    h.context.Math = Object.create(Math); h.context.Math.random = () => 0.999999;
    const args = {requestId: "batch500_execute", pageKey: "DB_Equipment_000", instanceId: "batch500_equipment", maxAttempts: 500};
    const result = h.call("DB_EnhanceEquipmentChunk", args);
    assert.strictEqual(result.attempted, 500);
    assert.strictEqual(result.succeeded, 4);
    assert.strictEqual(result.attemptResults.length, 500);
    assert(result.attemptResults.every(r => r.afterLevel === r.beforeLevel + (r.succeeded ? 1 : 0)));
    assert(result.attemptResults.some(r => !r.succeeded) && result.attemptResults.some(r => r.succeeded));
    assert.strictEqual(h.state.currency.GD, 500);
    assert.strictEqual(h.call("DB_EnhanceEquipmentChunk", args).attemptResults.length, 500);
    assert.strictEqual(h.state.currencyCalls, 1);
    assert(h.state.internal.DB_Transaction_v1.length < 100000, "Batch journal must remain bounded");
}
{
    const {h, args} = growthHarness();
    const master = JSON.parse(h.state.title.DB_Master_v1);
    master.dragonGrowth.D.base++;
    h.state.title.DB_Master_v1 = JSON.stringify(master);
    assert.strictEqual(h.call("DB_GrowDragonBatch", args).code, "GROWTH_CONFLICT");
    assert.strictEqual(h.state.currencyCalls, 0);
}
{
    const {h, args} = growthHarness();
    const stock = JSON.parse(h.state.readOnly.DB_Resources_v1);
    stock.minerals[1].quantity = 1;
    h.state.readOnly.DB_Resources_v1 = JSON.stringify(stock);
    const result = h.call("DB_GrowDragonBatch", args);
    assert.strictEqual(result.attempted, 1);
    assert.strictEqual(result.stoppedBy, "NO_MATERIALS");
    assert.strictEqual(h.state.currency.GD, 985);
}
{
    const {h, args} = growthHarness();
    const loadout = JSON.parse(h.state.readOnly.DB_Loadout_v1);
    loadout.entries[0].dragonIds[0] = args.instanceId;
    h.state.readOnly.DB_Loadout_v1 = JSON.stringify(loadout);
    assert.strictEqual(h.call("DB_GrowDragonBatch", args).code, "DRAGON_BUSY");
    assert.strictEqual(h.state.currencyCalls, 0);
}
console.log("Batch boundary tests passed: 500 outcomes, rule conflicts, insufficient materials and busy dragons");

// Hatch time-skip uses server time and RB; it never grants or rerolls a reward.
function hatchSkipHarness(seconds = 1201) {
    const h = createHarness();
    h.state.currency = { GD: 1234, RB: 20 };
    h.state.title.DB_Master_v1 = JSON.stringify({schemaVersion:1,nest:{hatchingTimeSkip:{secondsPerRuby:600}}});
    h.state.readOnly.DB_Nest_v1 = JSON.stringify({schemaVersion:1,jobs:[{id:"hatch-one",kind:"Hatching",completedAtUtc:Math.floor(Date.now()/1000)+seconds,succeeded:true,reward:{instanceId:"saved-child",speciesId:"ice",grade:"A"}}]});
    return h;
}
{
    const h = hatchSkipHarness(), args = {requestId:"hatch_skip_0001",jobId:"hatch-one",maximumRuby:3};
    const reward = JSON.parse(h.state.readOnly.DB_Nest_v1).jobs[0].reward;
    const result = h.call("DB_SkipNestHatching", args);
    assert.strictEqual(result.ok,true);
    assert.deepStrictEqual(h.state.currency,{GD:1234,RB:17});
    assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_Nest_v1).jobs[0].reward,reward);
    assert.strictEqual(h.state.readOnly.DB_Dragons_000,undefined);
    assert.strictEqual(h.call("DB_SkipNestHatching",args).ok,true);
    assert.strictEqual(h.state.currencyCalls,1);
    assert.strictEqual(h.call("DB_SkipNestHatching",{...args,requestId:"hatch_skip_0002"}).code,"NEST_ALREADY_READY");
    assert.strictEqual(h.state.currencyCalls,1);
}
{
    const h=hatchSkipHarness(601), args={requestId:"hatch_skip_fault",jobId:"hatch-one",maximumRuby:2};
    h.state.failAfterCurrencyWrite=true;
    assert.strictEqual(h.call("DB_SkipNestHatching",args).ok,false);
    assert.strictEqual(h.state.currency.RB,18);
    assert.strictEqual(h.call("DB_SkipNestHatching",args).ok,true);
    assert.strictEqual(h.state.currencyCalls,1);
}
for (const scenario of ["insufficient","price-change","missing-job","wrong-kind"]) {
    const h=hatchSkipHarness(), args={requestId:"hatch_skip_reject",jobId:"hatch-one",maximumRuby:3};
    if(scenario==="insufficient") h.state.currency.RB=0;
    if(scenario==="missing-rule") h.state.title.DB_Master_v1="{}";
    if(scenario==="price-change") args.maximumRuby=1;
    if(scenario==="missing-job") args.jobId="absent";
    if(scenario==="wrong-kind") h.state.readOnly.DB_Nest_v1=h.state.readOnly.DB_Nest_v1.replace("Hatching","Breeding");
    const before=h.state.readOnly.DB_Nest_v1;
    assert.strictEqual(h.call("DB_SkipNestHatching",args).ok,false,scenario);
    assert.strictEqual(h.state.currencyCalls,0,scenario);
    assert.strictEqual(h.state.readOnly.DB_Nest_v1,before,scenario);
}
console.log("Hatch ruby skip: cost, preserved reward, idempotency, recovery and rejects passed");

// Newly approved defaults work without TitleData and supersede stale prices.
{
 const h=createHarness();
 let result=JSON.parse(h.call("DB_LocalStateRules",{}).message);
 const costs={D:100,C:300,B:1000,A:3000,S:15000},seconds={D:180,C:900,B:3600,A:14400,S:43200};
 for(const grade of Object.keys(costs)) {
  assert.strictEqual(result.nest.hatching[grade].goldCost,costs[grade]);
  assert.strictEqual(result.nest.hatching[grade].seconds,seconds[grade]);
  assert.strictEqual(Object.keys(result.nest.hatching[grade].speciesWeights).length,11);
  assert(Object.values(result.nest.hatching[grade].speciesWeights).every(w=>w===1));
 }
 assert.strictEqual(result.nest.hatchingTimeSkip.secondsPerRuby,600);
 h.state.title.DB_Master_v1=JSON.stringify({schemaVersion:1,dragonGrowth:{D:{base:123}},nest:{hatching:{D:{goldCost:999,speciesWeights:{fire:100}}},hatchingTimeSkip:{secondsPerRuby:1}}});
 result=JSON.parse(h.call("DB_LocalStateRules",{}).message);
 assert.strictEqual(result.nest.hatching.D.goldCost,100);
 assert.strictEqual(result.nest.hatching.D.speciesWeights.ice,1);
 assert.strictEqual(result.nest.hatchingTimeSkip.secondsPerRuby,600);
 assert.strictEqual(result.dragonGrowth.D.base,20);
}
for(const [seconds,expected] of [[1,1],[599,1],[600,1],[601,2],[900,2],[3600,6],[14400,24],[43200,72]]) {
 const h=hatchSkipHarness(seconds);delete h.state.title.DB_Master_v1;h.state.currency.RB=100;
 const response=h.call("DB_SkipNestHatching",{requestId:"approved_skip_boundary",jobId:"hatch-one",maximumRuby:expected});
 assert.strictEqual(response.ok,true,JSON.stringify(response));assert.strictEqual(h.state.currency.RB,100-expected);
}
console.log("Approved hatch rules: all grade prices/times, 11 equal species, 600-second ruby boundaries, no TitleData prerequisite");

// Independent hatch slots keep rewards and completion times isolated.
{
 const h=hatchSkipHarness(1200), state=JSON.parse(h.state.readOnly.DB_Nest_v1);
 state.unlockedHatchSlots=6;state.jobs[0].slot=0;
 state.jobs.push({...state.jobs[0],id:"hatch-two",slot:1,completedAtUtc:Math.floor(Date.now()/1000)+43200,reward:{instanceId:"other-child",speciesId:"gold",grade:"S"}});
 const other=JSON.stringify(state.jobs[1]);h.state.readOnly.DB_Nest_v1=JSON.stringify(state);
 const result=h.call("DB_SkipNestHatching",{requestId:"multiple_hatch_skip",jobId:"hatch-one",maximumRuby:2});
 assert.strictEqual(result.ok,true);const after=JSON.parse(h.state.readOnly.DB_Nest_v1);
 assert.strictEqual(after.unlockedHatchSlots,6);assert.strictEqual(JSON.stringify(after.jobs[1]),other);
 assert.strictEqual(h.state.currency.RB,18);
 const rules=JSON.parse(h.call("DB_LocalStateRules",{}).message);
 assert.strictEqual(rules.nest.hatchSlotCount,6);
 assert.deepStrictEqual(rules.nest.hatchUnlockCosts,[0,3000,10000,30000,100000,300000]);
}
console.log("Six hatch slots: quest unlock price parity and independent ruby completion passed");

{
 const h=createHarness(), master=JSON.parse(h.call("DB_LocalStateRules",{}).message);
 const csv=fs.readFileSync(path.join(__dirname,"../../Data/EquipmentGrade.csv"),"utf8").replace(/^\uFEFF/,"").trim().split(/\r?\n/);
 const headings=csv.shift().split(",");
 for(const row of csv){const fields=row.split(","),grade=fields[headings.indexOf("grade")];
  assert.strictEqual(master.dragonGrowth[grade].base,Number(fields[headings.indexOf("enhancementBaseGold")]));
  assert.strictEqual(master.dragonGrowth[grade].materialKind,"none");assert.strictEqual(master.dragonGrowth[grade].materialPerAttempt,0);
 }
}
console.log("Growth bases match equipment CSV for all five grades without TitleData");

// Per-option inherited values survive the normal local-state journal unchanged.
{
 const h=createHarness();h.state.currency.GD=2000;
 const child={instanceId:"inherited-child",speciesId:"fire",grade:"A",level:"1",skillIds:["FIRE_BASIC","ICE_BASIC"],skillValues:[{id:"FIRE_BASIC",basePercent:"160"},{id:"ICE_BASIC",basePercent:"145"}],investedGold:"0"};
 const page=JSON.stringify({schemaVersion:1,items:[child]});
 const save={requestId:"inherited_values_save",expectedGold:2000,gold:1000,documents:[{key:"DB_Dragons_000",before:null,json:page}]};
 assert.strictEqual(h.call("DB_CommitLocalState",save).ok,true);
 assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_Dragons_000).items[0].skillValues,child.skillValues);
 assert.strictEqual(h.call("DB_CommitLocalState",save).ok,true);assert.strictEqual(h.state.currency.GD,1000);
}
console.log("Inherited per-option values persist through local-state commit and retry");

// Fusion references the retained main level; journal retries preserve the anchor.
{
 const h=createHarness();h.state.currency.GD=2000;
 const dragon={instanceId:"fused-main",speciesId:"fire",grade:"B",level:"37",skillIds:["FIRE_BASIC","ICE_BASIC"],skillValues:[{id:"FIRE_BASIC",basePercent:"240",baseLevel:37},{id:"ICE_BASIC",basePercent:"100",baseLevel:37}],investedGold:"100"};
 const page=JSON.stringify({schemaVersion:1,items:[dragon]});
 const save={requestId:"fusion_values_save",expectedGold:2000,gold:1940,documents:[{key:"DB_Dragons_000",before:null,json:page}]};
 assert.strictEqual(h.call("DB_CommitLocalState",save).ok,true);
 assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_Dragons_000).items[0],dragon);
 assert.strictEqual(h.call("DB_CommitLocalState",save).ok,true);
 assert.strictEqual(h.state.currency.GD,1940);
}
console.log("Fusion reference levels persist through local-state commit and retry");

function codexHarness(records = [], dragons = []) {
 const h=createHarness();h.state.currency={GD:100,RB:7};
 h.state.readOnly.DB_Profile_v1=JSON.stringify({schemaVersion:1,activeClassId:"warrior"});
 h.state.readOnly.DB_Progress_v1=JSON.stringify({schemaVersion:1,codex:records,pity:[],research:[]});
 h.state.readOnly.DB_Dragons_000=JSON.stringify({schemaVersion:1,items:dragons});
 return h;
}
{
 const h=codexHarness(["fire_adult","DRG_003","thunder_adult","lightning_adult","ice_baby","DRG_001","invalid_adult"]);
 const result=h.call("DB_ReconcileCodexRewards",{requestId:"codex_alias_0001",forms:["DRG_033"],ruby:10000});
 assert.strictEqual(result.ok,true);assert.strictEqual(result.codexRewardRuby,10);
 assert.deepStrictEqual(result.codexRewardForms,["DRG_003","DRG_009"]);
 assert.deepStrictEqual(h.state.currency,{GD:100,RB:17});
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_alias_0001"}).reloadRequired,true);
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_alias_0002"}).codexRewardRuby,0);
 assert.strictEqual(h.state.currencyCalls,1);
 const transaction=JSON.parse(h.state.internal.DB_Transaction_v1);transaction.recent=[];h.state.internal.DB_Transaction_v1=JSON.stringify(transaction);
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_alias_0003"}).codexRewardRuby,0);
}
{
 const records=Array.from({length:11},(_,i)=>"DRG_"+String((i+1)*3).padStart(3,"0"));
 const h=codexHarness(records);
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_all_0001"}).codexRewardRuby,55);
 assert.strictEqual(h.state.currency.RB,62);
 h.state.readOnly.DB_Progress_v1=JSON.stringify({schemaVersion:1,codex:[]});
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_all_0002"}).codexRewardRuby,0);
 assert.strictEqual(JSON.parse(h.state.readOnly.DB_CodexRewards_v1).paidAdultForms.length,11);
}
{
 const h=codexHarness([], [{speciesId:"ice",grade:"S",level:"71"},{speciesId:"ice",grade:"S",level:"100"},
  {speciesId:"fire",grade:"A",level:"71"},{speciesId:"fog",grade:"S",level:"70"},{speciesId:"unknown",grade:"S",level:"90"}]);
 const r=h.call("DB_ReconcileCodexRewards",{requestId:"codex_inventory_0001"});
 assert.strictEqual(r.codexRewardRuby,5);assert.deepStrictEqual(r.codexRewardForms,["DRG_006"]);
}
{
 const h=codexHarness(["fire_child"]);
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_fake_0001",forms:["DRG_003"],amount:55}).codexRewardRuby,0);
 assert.strictEqual(h.state.currency.RB,7);
 const forged=h.call("DB_CommitLocalState",{requestId:"codex_forge_0001",gold:100,expectedGold:100,documents:[{key:"DB_CodexRewards_v1",before:null,json:JSON.stringify({schemaVersion:1,paidAdultForms:[]})}]});
 assert.strictEqual(forged.code,"INVALID_LOCAL_DOCUMENT");
}
for(const fault of ["failAfterCurrencyWrite","failNextReadOnlyWrite"]){
 const h=codexHarness(["fire_adult"]),args={requestId:"codex_recovery_"+fault};h.state[fault]=true;
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",args).ok,false);
 assert.strictEqual(h.state.currency.RB,12);
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",args).ok,true);
 assert.strictEqual(h.state.currency.RB,12);assert.strictEqual(h.state.currencyCalls,1);
 assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_CodexRewards_v1).paidAdultForms,["DRG_003"]);
}
{
 const h=codexHarness(["time_adult"]);h.state.currency.RB=2147483643;
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_cap_0001"}).code,"CURRENCY_OUT_OF_RANGE");
 assert.strictEqual(h.state.readOnly.DB_CodexRewards_v1,undefined);
 h.state.currency.RB=7;assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_cap_0001"}).codexRewardRuby,5);
}
{
 const h=codexHarness(["fire_adult"]);h.state.readOnly.DB_CodexRewards_v1=JSON.stringify({schemaVersion:1,paidAdultForms:["fire_baby"]});
 assert.strictEqual(h.call("DB_ReconcileCodexRewards",{requestId:"codex_invalid_0001"}).code,"INVALID_CODEX_REWARD_STATE");
 assert.strictEqual(h.state.currency.RB,7);
}
console.log("Adult codex rewards: server evidence, 5 RB per species, aliases, 55 RB cap, durable receipts, retries/recovery, forged client claims and balance caps passed");

function equipmentSaleHarness() {
    const h = createHarness("dragonbreeder.deploy.js");
    h.state.readOnly.DB_Loadout_v1 = JSON.stringify({ schemaVersion: 1, entries: [
        { classId: "warrior", equipmentIds: Array(8).fill(null) },
        { classId: "archer", equipmentIds: ["equipped", ...Array(7).fill(null)] }
    ] });
    h.state.readOnly.DB_Equipment_000 = JSON.stringify({ schemaVersion: 1, items: [
        { instanceId: "sale-d", grade: "D", enhancementLevel: "3" },
        { instanceId: "locked", grade: "A", enhancementLevel: "0", locked: true },
        { instanceId: "equipped", grade: "B", enhancementLevel: "0" }
    ] });
    h.state.readOnly.DB_Equipment_001 = JSON.stringify({ schemaVersion: 1, items: [
        { instanceId: "sale-s", grade: "S", enhancementLevel: "2" }
    ] });
    return h;
}

const saleItems = [
    { pageKey: "DB_Equipment_000", instanceId: "sale-d" },
    { pageKey: "DB_Equipment_001", instanceId: "sale-s" }
];
{
    const h = equipmentSaleHarness();
    const original = { ...h.state.readOnly };
    assert.strictEqual(h.call("DB_PreviewEquipmentSale", { items: saleItems }).saleGold, 626);
    assert.strictEqual(h.call("DB_SellEquipment", { requestId: "sale_changed_01", items: saleItems, expectedGold: 625 }).code, "SALE_QUOTE_CHANGED");
    for (const instanceId of ["locked", "equipped"])
        assert.strictEqual(h.call("DB_PreviewEquipmentSale", { items: [{ pageKey: "DB_Equipment_000", instanceId }] }).code, "EQUIPMENT_PROTECTED");
    assert.strictEqual(h.call("DB_PreviewEquipmentSale", { items: [saleItems[0], saleItems[0]] }).code, "INVALID_SALE_SELECTION");
    assert.deepStrictEqual(h.state.readOnly, original);
    assert.strictEqual(h.state.currency.GD, 0);
}
for (const fault of ["failAfterCurrencyWrite", "failNextReadOnlyWrite"]) {
    const h = equipmentSaleHarness();
    const args = { requestId: "sale_recovery_" + fault, items: saleItems, expectedGold: 626 };
    h.state[fault] = true;
    assert.strictEqual(h.call("DB_SellEquipment", args).ok, false);
    assert.strictEqual(h.call("DB_SellEquipment", args).ok, true);
    assert.strictEqual(h.call("DB_SellEquipment", args).reloadRequired, true);
    assert.strictEqual(h.state.currency.GD, 626);
    assert.strictEqual(h.state.currencyCalls, 1);
    assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_Equipment_000).items.map(item => item.instanceId), ["locked", "equipped"]);
    assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_Equipment_001).items, []);
}
console.log("Equipment sale: CSV-backed quote, stale quotes, locked/equipped items, multi-page removal and exactly-once payout passed");

{
    const h = equipmentSaleHarness();
    const gradePrices = { D: 20, C: 80, B: 180, A: 320, S: 500 };
    const stacks = Object.keys(gradePrices).map(grade => ({ grade, resourceId: "", quantity: 2 }));
    h.state.readOnly.DB_Resources_v1 = JSON.stringify({ schemaVersion: 1, eggs: stacks, minerals: stacks, scrollFragments: [] });
    delete h.state.readOnly.DB_Loadout_v1;
    for (const kind of ["egg", "mineral"]) {
        for (const [grade, price] of Object.entries(gradePrices)) {
            const quote = h.call("DB_PreviewEquipmentSale", { items: [{ kind, grade, resourceId: "", quantity: 2 }] });
            assert.strictEqual(quote.saleGold, price * 2);
        }
    }
    assert.strictEqual(h.state.currency.GD, 0);
}
{
    const h = equipmentSaleHarness();
    const egg = { kind: "egg", grade: "C", resourceId: "", quantity: 3 };
    const mineral = { kind: "mineral", grade: "S", resourceId: "mineral-a", quantity: 2 };
    const resources = {
        schemaVersion: 1,
        eggs: [{ grade: "C", quantity: 2 }, { grade: "C", resourceId: "", quantity: 2 }],
        minerals: [{ grade: "S", resourceId: "mineral-a", quantity: 3 }, { grade: "S", resourceId: "mineral-b", quantity: 9 }],
        scrollFragments: [{ grade: "C", resourceId: "book_fixture", quantity: 5 }]
    };
    h.state.readOnly.DB_Resources_v1 = JSON.stringify(resources);
    const original = { ...h.state.readOnly };
    assert.strictEqual(h.call("DB_PreviewEquipmentSale", { items: [egg, egg] }).code, "INVALID_SALE_SELECTION");
    assert.strictEqual(h.call("DB_PreviewEquipmentSale", { items: [{ ...mineral, quantity: 4 }] }).code, "RESOURCE_STOCK_CHANGED");

    const args = { requestId: "mixed_equipment_stack_sale", items: [saleItems[0], egg, mineral], expectedGold: 1266 };
    assert.strictEqual(h.call("DB_PreviewEquipmentSale", { items: args.items }).saleGold, args.expectedGold);
    assert.deepStrictEqual(h.state.readOnly, original);
    assert.strictEqual(h.call("DB_SellEquipment", { ...args, expectedGold: 1265 }).code, "SALE_QUOTE_CHANGED");
    assert.deepStrictEqual(h.state.readOnly, original);
    h.state.failNextReadOnlyWrite = true;
    assert.strictEqual(h.call("DB_SellEquipment", args).ok, false);
    assert.strictEqual(h.call("DB_SellEquipment", args).ok, true);
    assert.strictEqual(h.call("DB_SellEquipment", args).reloadRequired, true);
    assert.strictEqual(h.state.currency.GD, 1266);
    assert.strictEqual(h.state.currencyCalls, 1);
    const final = JSON.parse(h.state.readOnly.DB_Resources_v1);
    assert.deepStrictEqual(final.eggs.map(stack => stack.quantity), [0, 1]);
    assert.deepStrictEqual(final.minerals.map(stack => stack.quantity), [1, 9]);
    assert.deepStrictEqual(final.scrollFragments, resources.scrollFragments);
    assert.deepStrictEqual(JSON.parse(h.state.readOnly.DB_Equipment_000).items.map(item => item.instanceId), ["locked", "equipped"]);
}
console.log("Egg and mineral sale: all base prices, grouped stacks, mixed selection, stale stock and exactly-once payout passed");
