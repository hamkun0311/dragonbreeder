// Classic PlayFab CloudScript. Publish this file as the title's live revision.
// PlayerData and legacy virtual currency are separate stores: this journal
// resumes interrupted writes, but is not a distributed transaction or lock.

var DB_PROFILE = "DB_Profile_v1";
var DB_CHARACTERS = "DB_Characters_v1";
var DB_DRAGONS_0 = "DB_Dragons_000";
var DB_LOADOUT = "DB_Loadout_v1";
var DB_RESOURCES = "DB_Resources_v1";
var DB_PROGRESS = "DB_Progress_v1";
var DB_QUEST = "DB_Quest_v1";
var DB_TRANSACTION = "DB_Transaction_v1";
var DB_MASTER = "DB_Master_v1";
var DB_CODEX_REWARDS = "DB_CodexRewards_v1";

function dbAdultCodexId(record) {
    var species = ["fire", "ice", "thunder", "gold", "wind", "water", "earth", "dark", "silver", "fog", "time"];
    if (typeof record !== "string") return null;
    if (/^DRG_[0-9]{3}$/.test(record)) {
        var number = Number(record.slice(4));
        return number >= 3 && number <= 33 && number % 3 === 0 ? record : null;
    }
    var match = /^(fire|ice|lightning|thunder|gold|wind|water|earth|dark|silver|fog|time)_adult$/.exec(record);
    if (!match) return null;
    var name = match[1] === "lightning" ? "thunder" : match[1];
    return "DRG_" + ("000" + ((species.indexOf(name) + 1) * 3)).slice(-3);
}

// No client form list or local display cache authorizes a reward. The separate
// read-only receipt is excluded from DB_CommitLocalState's document whitelist.
handlers.DB_ReconcileCodexRewards = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID");
        var transaction = dbReadTransaction();
        if (transaction.pending) return transaction.pending.requestId === args.requestId ? dbResume(transaction) : dbFail("TRANSACTION_PENDING");
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        var stored = server.GetUserReadOnlyData({ PlayFabId: currentPlayerId });
        var profile = dbParse(dbValue(stored, DB_PROFILE), null);
        if (!profile || profile.schemaVersion !== 1) return dbFail("PROFILE_MISSING");
        var progress = dbParse(dbValue(stored, DB_PROGRESS), null);
        if (!progress || progress.schemaVersion !== 1 || !Array.isArray(progress.codex)) return dbFail("INVALID_PROGRESS_STATE");
        var receipt = dbParse(dbValue(stored, DB_CODEX_REWARDS), { schemaVersion: 1, paidAdultForms: [] });
        if (!receipt || receipt.schemaVersion !== 1 || !Array.isArray(receipt.paidAdultForms) || receipt.paidAdultForms.some(function (id) { return dbAdultCodexId(id) !== id; }))
            return dbFail("INVALID_CODEX_REWARD_STATE");
        var eligible = {}, paid = {};
        receipt.paidAdultForms.forEach(function (id) { paid[id] = true; });
        progress.codex.forEach(function (record) { var id = dbAdultCodexId(record); if (id) eligible[id] = true; });
        Object.keys(stored.Data || {}).filter(function (key) { return /^DB_Dragons_[0-9]{3}$/.test(key); }).forEach(function (key) {
            var page = dbParse(dbValue(stored, key), null);
            if (!page || page.schemaVersion !== 1 || !Array.isArray(page.items)) throw new Error("INVALID_DRAGON_STATE");
            page.items.forEach(function (dragon) {
                if (!dragon || !/^[0-9]+$/.test(String(dragon.level))) return;
                var level = Number(dragon.level), rank = ENHANCE_GRADES.indexOf(dragon.grade);
                if (rank < 0 || !dbSafeInteger(level) || level < 71 || level > DRAGON_GROWTH_LEVEL_CAP[rank]) return;
                var id = dbAdultCodexId(dragon.speciesId + "_adult"); if (id) eligible[id] = true;
            });
        });
        var rewards = Object.keys(eligible).filter(function (id) { return !paid[id]; }).sort();
        if (!rewards.length) return { ok: true, code: "CODEX_REWARDS_CURRENT", changes: [{ key: DB_CODEX_REWARDS, json: JSON.stringify(receipt) }], balances: [], codexRewardRuby: 0, codexRewardForms: [] };
        rewards.forEach(function (id) { paid[id] = true; });
        receipt.paidAdultForms = Object.keys(paid).sort();
        var writes = {}; writes[DB_CODEX_REWARDS] = JSON.stringify(receipt);
        return dbExecute(args.requestId, writes, "RB", rewards.length * 5, { ok: true, code: "CODEX_REWARDS_GRANTED", codexRewardRuby: rewards.length * 5, codexRewardForms: rewards });
    });
};

// Approved 2026-11-04: prices, grade durations and uniform eleven species.
var DB_NEST_HATCH_GOLD = { D: 100, C: 300, B: 1000, A: 3000, S: 15000 };
var DB_NEST_HATCH_SECONDS = { D: 180, C: 900, B: 3600, A: 14400, S: 43200 };
var DB_NEST_SECONDS_PER_RUBY = 600;
function dbApplyNestHatchingRules(master) {
    var object = function (value) { return value && typeof value === "object" && !Array.isArray(value); };
    if (!object(master.nest)) master.nest = {};
    if (!object(master.nest.hatching)) master.nest.hatching = {};
    var species = ["fire", "ice", "thunder", "gold", "wind", "water", "earth", "dark", "silver", "fog", "time"];
    Object.keys(DB_NEST_HATCH_GOLD).forEach(function (grade) {
        var rule = master.nest.hatching[grade];
        if (!object(rule)) rule = master.nest.hatching[grade] = {};
        rule.goldCost = DB_NEST_HATCH_GOLD[grade]; rule.seconds = DB_NEST_HATCH_SECONDS[grade];
        rule.speciesWeights = {};
        species.forEach(function (id) { rule.speciesWeights[id] = 1; });
    });
    if (!object(master.nest.hatchingTimeSkip)) master.nest.hatchingTimeSkip = {};
    master.nest.hatchingTimeSkip.secondsPerRuby = DB_NEST_SECONDS_PER_RUBY;
    master.nest.hatchSlotCount = 6;
    master.nest.hatchUnlockCosts = [0, 3000, 10000, 30000, 100000, 300000];
}

// Approved 2026-11-05: growth A equals equipment enhancement base gold.
function dbApplyDragonGrowthRules(master) {
    var bases = {D:20,C:50,B:100,A:200,S:500}, caps = {D:15,C:30,B:50,A:70,S:100};
    if (!master.dragonGrowth || typeof master.dragonGrowth !== "object" || Array.isArray(master.dragonGrowth)) master.dragonGrowth = {};
    Object.keys(bases).forEach(function (grade) {
        master.dragonGrowth[grade] = {base:bases[grade],maxLevel:caps[grade],materialKind:"none",materialPerAttempt:0};
    });
}

// Local gameplay supplies the outcome; this endpoint only validates and persists
// a batch. Currency remains in PlayFab legacy VC and uses the recovery journal.
handlers.DB_LocalStateRules = function () {
    return dbCall(function () {
        var data = server.GetTitleData({ Keys: [DB_MASTER] });
        var master = dbParse(data.Data && data.Data[DB_MASTER], null);
        if (!master) master = { schemaVersion: 1 };
        if (master.schemaVersion !== 1) return dbFail("MASTER_SCHEMA_UNSUPPORTED");
        if (!master.localCapabilities || typeof master.localCapabilities !== "object" || Array.isArray(master.localCapabilities)) master.localCapabilities = {};
        master.localCapabilities.nestJobs = true;
        master.localCapabilities.nestRubySkip = true;
        master.localCapabilities.codexAdultRewards = true;
        master.localCapabilities.lottery = true;
        master.localCapabilities.characterTraining = dbCharacterTrainingRulesReady();
        master.localCapabilities.characterSnapshot = true;
        master.characterTraining = DB_DEVELOPER_CATALOG.characterTraining || null;
        dbApplyNestHatchingRules(master);
        dbApplyDragonGrowthRules(master);
        return { ok: true, message: JSON.stringify(master) };
    });
};

// Flush the local job document before calling. Only this server endpoint spends
// RB; completion does not grant the reward or reroll the saved hatch result.
handlers.DB_SkipNestHatching = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID");
        var transaction = dbReadTransaction();
        if (transaction.pending) return transaction.pending.requestId === args.requestId ? dbResume(transaction) : dbFail("TRANSACTION_PENDING");
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (typeof args.jobId !== "string" || !args.jobId || !dbSafeInteger(args.maximumRuby) || args.maximumRuby < 1 || args.maximumRuby > MAX_CURRENCY)
            return dbFail("INVALID_NEST_SKIP");
        var stored = dbRead(["DB_Nest_v1"]), nest = dbParse(dbValue(stored, "DB_Nest_v1"), null);
        if (!nest || nest.schemaVersion !== 1 || !Array.isArray(nest.jobs)) return dbFail("INVALID_NEST_STATE");
        var jobs = nest.jobs.filter(function (job) { return job && job.id === args.jobId && job.kind === "Hatching"; });
        if (jobs.length !== 1 || !jobs[0].reward || !dbSafeInteger(jobs[0].completedAtUtc)) return dbFail("NEST_JOB_MISSING");
        var now = Math.floor(Date.now() / 1000), remaining = jobs[0].completedAtUtc - now;
        if (remaining <= 0) return { ok: true, code: "NEST_ALREADY_READY", changes: [], balances: [] };
        var cost = Math.ceil(remaining / DB_NEST_SECONDS_PER_RUBY);
        if (!dbSafeInteger(cost) || cost < 1 || cost > args.maximumRuby) return dbFail("NEST_SKIP_PRICE_CHANGED");
        if (dbGetCurrency("RB") < cost) return dbFail("NOT_ENOUGH_RUBY");
        jobs[0].completedAtUtc = now;
        var writes = { DB_Nest_v1: JSON.stringify(nest) };
        return dbExecute(args.requestId, writes, "RB", -cost, { ok: true, code: "NEST_HATCH_READY" });
    });
};

// Editor developer inventory grants are server-gated and never accept a target
// account, currency balance, arbitrary document or full inventory replacement.
handlers.DB_GrantDeveloperInventory = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID");
        if (!Array.isArray(args.entries) || args.entries.length < 1 || args.entries.length > 20)
            return dbFail("INVALID_DEVELOPER_ENTRIES");
        var entries = args.entries.map(function (entry) { return dbDeveloperEntry(entry, false); });
        var signature = JSON.stringify(entries.map(function (e) { return [e.kind, e.itemId, e.grade, e.quantity, e.level,
            e.enhancementLevel, e.optionValue, e.optionCount, e.skillCount, e.investedGold, e.locked]; }));
        if (dbUtf8Bytes(signature) > 3000) return dbFail("DEVELOPER_REQUEST_TOO_LARGE");
        var total = entries.reduce(function (sum, entry) { return sum + entry.quantity; }, 0);
        var transaction = dbReadTransaction();
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId) return dbFail("TRANSACTION_PENDING");
            if (!transaction.pending.developerReceipt || transaction.pending.developerReceipt.signature !== signature)
                return dbFail("REQUEST_ID_REUSED");
            return dbResume(transaction);
        }
        var receiptKey = "DB_DeveloperGrant_" + args.requestId;
        var old = dbParse(dbValue(server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [receiptKey] }), receiptKey), null);
        if (old) return old.signature === signature ?
            { ok: true, code: "DEVELOPER_INVENTORY_GRANTED", reloadRequired: true, changes: [], balances: [] } : dbFail("REQUEST_ID_REUSED");
        if (dbRecent(transaction, args.requestId)) return dbFail("REQUEST_ID_REUSED");
        // A completed receipt or an already accepted journal may be recovered
        // after permissions/catalogs change. Only a new grant needs authorization.
        var title = server.GetTitleData({ Keys: ["DB_DeveloperInventory_v1"] });
        var config = dbParse(title.Data && title.Data.DB_DeveloperInventory_v1, null);
        if (!config || config.enabled !== true) return dbFail("DEVELOPER_GRANT_DISABLED");
        if (!Array.isArray(config.allowedPlayFabIds) || !config.allowedPlayFabIds.some(function (id) {
            return typeof id === "string" && id.toUpperCase() === currentPlayerId.toUpperCase();
        })) return dbFail("DEVELOPER_ACCOUNT_NOT_ALLOWED");
        var maximum = config.maxItemsPerRequest === undefined ? 100 : config.maxItemsPerRequest;
        if (!dbSafeInteger(maximum) || maximum < 1 || maximum > 500) return dbFail("INVALID_DEVELOPER_CONFIG");
        if (total > maximum) return dbFail("DEVELOPER_GRANT_LIMIT");
        entries.forEach(function (entry) { dbDeveloperEntry(entry, true); });
        var stored = server.GetUserReadOnlyData({ PlayFabId: currentPlayerId });
        var profile = dbParse(dbValue(stored, DB_PROFILE), null);
        if (!profile || profile.schemaVersion !== 1) return dbFail("PROFILE_MISSING");
        var equipment = dbDeveloperPages(stored, "DB_Equipment_");
        var dragons = dbDeveloperPages(stored, "DB_Dragons_");
        var resources = dbParse(dbValue(stored, DB_RESOURCES), { schemaVersion: 1, eggs: [], minerals: [], scrollFragments: [] });
        if (!resources || resources.schemaVersion !== 1) return dbFail("INVALID_RESOURCE_STATE");
        var writes = {}, resourceChanged = false, progress = null, index = 0;
        for (var i = 0; i < entries.length; i++) {
            var e = entries[i];
            if (e.kind === "equipment") {
                var definition = DB_DEVELOPER_CATALOG.equipment[e.itemId];
                var optionIds = [definition.option].concat(DB_DEVELOPER_CATALOG.options).filter(function (id, n, all) { return all.indexOf(id) === n; });
                for (var n = 0; n < e.quantity; n++) dbDeveloperAppend(equipment, {
                    instanceId: "dev_eq_" + args.requestId + "_" + index++, itemType: definition.type, equipmentSlot: definition.slot,
                    grade: e.grade, enhancementLevel: String(e.enhancementLevel), locked: e.locked,
                    options: optionIds.slice(0, e.optionCount).map(function (id) { return { id: id, value: String(e.optionValue) }; })
                }, writes);
            } else if (e.kind === "dragon") {
                if (!progress) {
                    progress = dbParse(dbValue(stored, DB_PROGRESS), null);
                    if (!progress || progress.schemaVersion !== 1 || !Array.isArray(progress.codex)) return dbFail("INVALID_PROGRESS_STATE");
                }
                var speciesId = e.itemId === "lightning" ? "thunder" : e.itemId;
                var ownSkill = DB_DEVELOPER_CATALOG.dragons[speciesId];
                var skillPool = [ownSkill].concat(Object.keys(DB_DEVELOPER_CATALOG.dragons).map(function (species) { return DB_DEVELOPER_CATALOG.dragons[species]; }))
                    .filter(function (id, n, all) { return all.indexOf(id) === n; });
                for (n = 0; n < e.quantity; n++) dbDeveloperAppend(dragons, {
                    instanceId: "dev_dr_" + args.requestId + "_" + index++, speciesId: speciesId, grade: e.grade,
                    level: String(e.level), investedGold: String(e.investedGold), locked: e.locked, skillIds: skillPool.slice(0, e.skillCount)
                }, writes);
                var codexId = speciesId + (e.level <= 30 ? "_baby" : e.level <= 70 ? "_child" : "_adult");
                if (progress.codex.indexOf(codexId) < 0) progress.codex.push(codexId);
            } else {
                var field = e.kind === "egg" ? "eggs" : e.kind === "mineral" ? "minerals" : "scrollFragments";
                if (resources[field] === undefined || resources[field] === null) resources[field] = [];
                if (!Array.isArray(resources[field])) return dbFail("INVALID_RESOURCE_STATE");
                var resourceId = e.kind === "fragment" ? e.itemId : "";
                var stack = null, owned = 0;
                for (n = 0; n < resources[field].length; n++) {
                    var current = resources[field][n];
                    if (!current || !dbSafeInteger(current.quantity) || current.quantity < 0) return dbFail("INVALID_RESOURCE_STATE");
                    if (current.grade === e.grade && (current.resourceId || "") === resourceId) { if (!stack) stack = current; owned += current.quantity; }
                }
                if (!dbSafeInteger(owned) || owned + e.quantity > MAX_CURRENCY) return dbFail("RESOURCE_QUANTITY_OUT_OF_RANGE");
                if (!stack) { stack = { grade: e.grade, resourceId: resourceId, quantity: 0 }; resources[field].push(stack); }
                stack.quantity += e.quantity; resourceChanged = true;
            }
        }
        var eggCount = (resources.eggs || []).reduce(function (sum, egg) {
            if (!egg || !dbSafeInteger(egg.quantity) || egg.quantity < 0) throw new Error("INVALID_RESOURCE_STATE");
            return sum + egg.quantity;
        }, 0);
        if (equipment.count + eggCount > 500) return dbFail("INVENTORY_CAPACITY_EXCEEDED");
        if (resourceChanged) writes[DB_RESOURCES] = JSON.stringify(resources);
        if (progress) writes[DB_PROGRESS] = JSON.stringify(progress);
        for (var key in writes) if (dbUtf8Bytes(writes[key]) > 8192) return dbFail("INVENTORY_DOCUMENT_TOO_LARGE");
        return dbExecute(args.requestId, writes, null, 0, {
            ok: true, code: "DEVELOPER_INVENTORY_GRANTED", message: String(total) + "개의 테스트 아이템을 추가했습니다."
        }, { schemaVersion: 1, signature: signature, grantedAtUtc: new Date().toISOString() });
    });
};

function dbDeveloperEntry(input, validateCatalog) {
    if (!input || typeof input !== "object" || Array.isArray(input)) throw new Error("INVALID_DEVELOPER_ENTRY");
    var e = { kind: input.kind, itemId: input.itemId || "", grade: input.grade, quantity: input.quantity,
        level: input.level === undefined ? 1 : input.level,
        enhancementLevel: input.enhancementLevel === undefined ? 0 : input.enhancementLevel,
        optionValue: input.optionValue === undefined ? 1 : input.optionValue,
        optionCount: input.optionCount === undefined ? 1 : input.optionCount,
        skillCount: input.skillCount === undefined ? 1 : input.skillCount,
        investedGold: input.investedGold === undefined ? 0 : input.investedGold,
        locked: input.locked === undefined ? false : input.locked };
    var rank = ENHANCE_GRADES.indexOf(e.grade);
    if (rank < 0 || !dbSafeInteger(e.quantity) || e.quantity < 1 || e.quantity > 500 || typeof e.locked !== "boolean") throw new Error("INVALID_DEVELOPER_ENTRY");
    if (e.kind === "equipment") {
        var item = DB_DEVELOPER_CATALOG.equipment[e.itemId];
        if (validateCatalog !== false && (!item || item.grade !== e.grade || !dbSafeInteger(e.enhancementLevel) || e.enhancementLevel < 0 || e.enhancementLevel > (ENHANCE_LEVEL_CAP[rank] === null ? MAX_CURRENCY : ENHANCE_LEVEL_CAP[rank]) ||
            !dbSafeInteger(e.optionCount) || e.optionCount < 1 || e.optionCount > [2,3,4,6,8][rank] ||
            !dbSafeInteger(e.optionValue) || e.optionValue < 1 || e.optionValue > (ENHANCE_OPTION_CAP[rank] === null ? MAX_CURRENCY : ENHANCE_OPTION_CAP[rank]))) throw new Error("INVALID_DEVELOPER_EQUIPMENT");
        e.level = e.skillCount = e.investedGold = 0;
    } else if (e.kind === "dragon") {
        if (validateCatalog !== false && (!Object.prototype.hasOwnProperty.call(DB_DEVELOPER_CATALOG.dragons, e.itemId === "lightning" ? "thunder" : e.itemId) ||
            !dbSafeInteger(e.level) || e.level < 1 || e.level > DRAGON_GROWTH_LEVEL_CAP[rank] ||
            !dbSafeInteger(e.skillCount) || e.skillCount < 1 || e.skillCount > [2,4,6,8,11][rank] ||
            !dbSafeInteger(e.investedGold) || e.investedGold < 0 || e.investedGold > MAX_CURRENCY)) throw new Error("INVALID_DEVELOPER_DRAGON");
        e.enhancementLevel = e.optionValue = e.optionCount = 0;
    } else if (e.kind === "egg" || e.kind === "mineral" || e.kind === "fragment") {
        if (validateCatalog !== false && (e.kind === "fragment" ? DB_DEVELOPER_CATALOG.fragments[e.itemId] !== e.grade : e.itemId !== "")) throw new Error("INVALID_DEVELOPER_RESOURCE");
        e.level = e.enhancementLevel = e.optionValue = e.optionCount = e.skillCount = e.investedGold = 0; e.locked = false;
    } else throw new Error("INVALID_DEVELOPER_KIND");
    return e;
}

function dbDeveloperPages(stored, prefix) {
    var pages = { prefix: prefix, keys: [], values: {}, ids: {}, count: 0 };
    var pattern = prefix === "DB_Equipment_" ? /^DB_Equipment_[0-9]{3}$/ : /^DB_Dragons_[0-9]{3}$/;
    for (var key in stored.Data) if (Object.prototype.hasOwnProperty.call(stored.Data, key) && pattern.test(key)) {
        var page = dbParse(dbValue(stored, key), null);
        if (!page || page.schemaVersion !== 1 || !Array.isArray(page.items)) throw new Error("INVALID_INVENTORY_PAGE");
        for (var i = 0; i < page.items.length; i++) {
            var item = page.items[i];
            if (!item || typeof item.instanceId !== "string" || !item.instanceId || pages.ids[item.instanceId]) throw new Error("INVALID_INVENTORY_PAGE");
            pages.ids[item.instanceId] = true; pages.count++;
        }
        pages.keys.push(key); pages.values[key] = page;
    }
    pages.keys.sort(); return pages;
}

function dbDeveloperAppend(pages, item, writes) {
    if (pages.ids[item.instanceId]) throw new Error("DEVELOPER_INSTANCE_EXISTS");
    var inserted = false;
    for (var i = 0; i < pages.keys.length; i++) {
        var key = pages.keys[i], page = pages.values[key]; page.items.push(item);
        var json = JSON.stringify(page);
        if (dbUtf8Bytes(json) <= 8192) { writes[key] = json; inserted = true; break; }
        page.items.pop();
    }
    if (!inserted) {
        var n = 0;
        while (n < 1000 && pages.values[pages.prefix + ("000" + n).slice(-3)]) n++;
        if (n === 1000) throw new Error("INVENTORY_PAGE_KEYS_EXHAUSTED");
        key = pages.prefix + ("000" + n).slice(-3);
        page = { schemaVersion: 1, items: [item] }; json = JSON.stringify(page);
        if (dbUtf8Bytes(json) > 8192) throw new Error("INVENTORY_DOCUMENT_TOO_LARGE");
        pages.keys.push(key); pages.keys.sort(); pages.values[key] = page; writes[key] = json;
    }
    pages.ids[item.instanceId] = true; pages.count++;
}

// The generated catalog is derived from Equipment_Master.csv/Dragon_Master.csv.
// Preserve unchanged legacy rows; never introduce or modify an unknown item.
function dbLocalCatalogItem(item, equipment) {
    if (!item || typeof item.instanceId !== "string" || !item.instanceId || ENHANCE_GRADES.indexOf(item.grade) < 0) return false;
    if (!equipment) {
        var species = String(item.speciesId || "").trim().toLowerCase();
        if (species === "lightning") species = "thunder";
        return Object.prototype.hasOwnProperty.call(DB_DEVELOPER_CATALOG.dragons, species);
    }
    var type = String(item.itemType || "").trim().toUpperCase();
    if (type === "ARROWS") type = "ARROW";
    var slot = String(item.equipmentSlot || "").trim().toLowerCase();
    if (slot === "head") slot = "helmet";
    return Object.keys(DB_DEVELOPER_CATALOG.equipment).some(function (id) {
        var definition = DB_DEVELOPER_CATALOG.equipment[id];
        return definition.type.toUpperCase() === type && definition.grade === item.grade && definition.slot.toLowerCase() === slot;
    });
}
function dbLocalCatalogDocument(key, value, previous) {
    var equipment = /^DB_Equipment_/.test(key), dragons = /^DB_Dragons_/.test(key), nest = key === "DB_Nest_v1";
    if (!equipment && !dragons && !nest) return true;
    var items = nest ? value.jobs : value.items;
    if (!Array.isArray(items)) return false;
    var oldItems = previous && (nest ? previous.jobs : previous.items);
    oldItems = Array.isArray(oldItems) ? oldItems : [];
    return items.every(function (entry) {
        var item = nest ? entry && entry.reward : entry;
        if (dbLocalCatalogItem(item, equipment)) return true;
        return !!item && oldItems.some(function (old) {
            var prior = nest ? old && old.reward : old;
            return prior && item.instanceId === prior.instanceId && JSON.stringify(item) === JSON.stringify(prior);
        });
    });
}

function dbCharacterTrainingRulesReady() {
    var r = DB_DEVELOPER_CATALOG.characterTraining;
    return !!r && ["baseAttack", "baseHp", "percentPerLevel"].every(function (k) { return dbSafeInteger(r[k]) && r[k] > 0; }) &&
        dbSafeInteger(r.growthBaseGold) && r.growthBaseGold >= 0 && ENHANCE_GRADES.indexOf(r.costGrade) >= 0 && r.costFormula === "quadratic-5-0.5-v1";
}
function dbCharacterTrainingCost(before, after) {
    if (!dbCharacterTrainingRulesReady() || !before || !after || before.schemaVersion !== 1 || after.schemaVersion !== 1 ||
        !Array.isArray(before.entries) || !Array.isArray(after.entries) || before.entries.length !== after.entries.length) return null;
    var r = DB_DEVELOPER_CATALOG.characterTraining, total = 0, seen = {};
    for (var i = 0; i < before.entries.length; i++) {
        var old = before.entries[i], next = after.entries[i];
        if (!old || !next || CLASS_IDS.indexOf(old.classId) < 0 || next.classId !== old.classId || seen[old.classId]) return null;
        seen[old.classId] = true;
        var copy = JSON.parse(JSON.stringify(next));
        for (var j = 0; j < 2; j++) {
            var stat = j === 0 ? "attack" : "hp", field = stat + "MasteryLevel";
            if (!/^\d+$/.test(String(old[field])) || !/^\d+$/.test(String(next[field]))) return null;
            var start = Number(old[field]), end = Number(next[field]), count = end - start;
            if (!dbSafeInteger(start) || !dbSafeInteger(end) || start < 0 || count < 0 || end > 2147483647) return null;
            for (var level = start; level < end; level++) {
                var growthLevel = level + 1;
                total += Math.floor(r.growthBaseGold + 5 * growthLevel + 0.5 * growthLevel * growthLevel);
                if (!dbSafeInteger(total) || total > MAX_CURRENCY) return null;
            }
            copy[field] = old[field];
        }
        if (JSON.stringify(copy) !== JSON.stringify(old)) return null;
    }
    var document = JSON.parse(JSON.stringify(after)); document.entries = before.entries;
    return JSON.stringify(document) === JSON.stringify(before) ? total : null;
}

function dbCharacterSnapshotResult(writes, gold) {
    return { ok: true, code: "CHARACTER_STATE_SAVED", changes: Object.keys(writes).map(function (key) {
        return { key: key, json: writes[key] };
    }), balances: [{ code: "GD", value: gold }] };
}

function dbValidateCharacterSnapshot(stored, writes) {
    function current(key) { return dbParse(dbValue(stored, key), null); }
    function final(key) { return dbParse(writes.hasOwnProperty(key) ? writes[key] : dbValue(stored, key), null); }
    var profile = final(DB_PROFILE), oldProfile = current(DB_PROFILE), loadout = final(DB_LOADOUT), oldLoadout = current(DB_LOADOUT), characters = current(DB_CHARACTERS);
    if (!profile || !oldProfile || !loadout || !oldLoadout || !characters ||
        !Array.isArray(characters.entries) || !Array.isArray(loadout.entries) || !Array.isArray(oldLoadout.entries) ||
        loadout.schemaVersion !== 1 || loadout.entries.length !== oldLoadout.entries.length || loadout.entries.length !== characters.entries.length)
        return dbFail("CORRUPT_PLAYER_DATA", "Character snapshot structures are invalid.");
    var owned = {};
    for (var i = 0; i < characters.entries.length; i++) {
        var c = characters.entries[i];
        if (!c || CLASS_IDS.indexOf(c.classId) < 0 || owned[c.classId]) return dbFail("CORRUPT_PLAYER_DATA", "Invalid owned class list.");
        owned[c.classId] = true;
    }
    if (!owned[profile.activeClassId]) return dbFail("CLASS_NOT_OWNED");
    var copy = JSON.parse(JSON.stringify(profile)); copy.activeClassId = oldProfile.activeClassId;
    if (JSON.stringify(copy) !== JSON.stringify(oldProfile)) return dbFail("INVALID_CHARACTER_SNAPSHOT", "Only activeClassId may change in the profile.");
    var equipment = {}, dragons = {}, allKeys = Object.keys(stored.Data || {}).concat(Object.keys(writes));
    allKeys.forEach(function (key) {
        var target = /^DB_Equipment_[0-9]{3}$/.test(key) ? equipment : /^DB_Dragons_[0-9]{3}$/.test(key) ? dragons : null;
        if (!target) return;
        var page = final(key);
        (page && Array.isArray(page.items) ? page.items : []).forEach(function (item) { if (item) target[item.instanceId] = item; });
    });
    var types = { helmet: ["Helmet","warrior|archer"], hat: ["Helmet","wizard|priest"], armor: ["Armor","all"],
        sword: ["Weapon","warrior"], bow: ["Weapon","archer"], staff: ["Weapon","priest"], wand: ["Weapon","wizard"],
        shield: ["Offhand","warrior"], arrow: ["Offhand","archer"], arrows: ["Offhand","archer"],
        magicbook: ["Offhand","priest"], magicorb: ["Offhand","wizard"], gloves: ["Gloves","all"],
        boots: ["Boots","all"], necklace: ["Necklace","all"], ring: ["Ring","all"] };
    var slotNames = ["Weapon","Helmet","Gloves","Boots","Necklace","Armor","Ring","Offhand"], seenClasses = {};
    for (i = 0; i < loadout.entries.length; i++) {
        var row = loadout.entries[i], old = oldLoadout.entries[i];
        if (!row || !old || row.classId !== old.classId || !owned[row.classId] || seenClasses[row.classId])
            return dbFail("INVALID_CHARACTER_SNAPSHOT", "Loadout ownership/order cannot change.");
        seenClasses[row.classId] = true;
        if (!Array.isArray(row.equipmentIds) || row.equipmentIds.length !== 8 || !Array.isArray(row.dragonIds) || row.dragonIds.length !== 3)
            return dbFail("INVALID_LOADOUT");
        copy = JSON.parse(JSON.stringify(row)); copy.equipmentIds = old.equipmentIds; copy.dragonIds = old.dragonIds;
        if (JSON.stringify(copy) !== JSON.stringify(old)) return dbFail("INVALID_CHARACTER_SNAPSHOT", "Other loadout fields cannot change.");
        for (var kind = 0; kind < 2; kind++) {
            var ids = kind === 0 ? row.equipmentIds : row.dragonIds, seen = {};
            for (var j = 0; j < ids.length; j++) {
                var id = ids[j]; if (id === null) continue;
                if (typeof id !== "string" || !id.length || seen[id]) return dbFail("ALREADY_EQUIPPED", "Invalid or duplicated instance ID.");
                seen[id] = true;
                var item = (kind === 0 ? equipment : dragons)[id];
                if (!item) return dbFail("ITEM_NOT_FOUND", "An equipped instance is not owned.");
                if (kind === 0) {
                    var definition = types[String(item.itemType).toLowerCase()], slot = String(item.equipmentSlot).toLowerCase();
                    if (slot === "head") slot = "helmet";
                    if (!definition || ENHANCE_GRADES.indexOf(String(item.grade).toUpperCase()) < 0 || definition[0] !== slotNames[j] ||
                        slot !== definition[0].toLowerCase() || definition[1] !== "all" && definition[1].split("|").indexOf(row.classId) < 0)
                        return dbFail("SLOT_MISMATCH");
                }
            }
        }
    }
    copy = JSON.parse(JSON.stringify(loadout)); copy.entries = oldLoadout.entries;
    return JSON.stringify(copy) === JSON.stringify(oldLoadout) ? null : dbFail("INVALID_CHARACTER_SNAPSHOT");
}

function dbCommitLocalState(args, characterSnapshot) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID");
        var transaction = dbReadTransaction();
        var receipt = dbRecent(transaction, args.requestId);
        if (receipt) return dbAlreadyApplied(receipt);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId) return dbFail("TRANSACTION_PENDING");
            return dbResume(transaction);
        }
        if (!dbSafeInteger(args.gold) || args.gold < 0 || args.gold > MAX_CURRENCY ||
            !dbSafeInteger(args.expectedGold) || !Array.isArray(args.documents) ||
            args.documents.length > 100 || dbUtf8Bytes(JSON.stringify(args)) > 2 * 1024 * 1024) return dbFail("INVALID_LOCAL_STATE");
        var keys = [], writes = {};
        for (var i = 0; i < args.documents.length; i++) {
            var doc = args.documents[i];
            if (!doc || (!/^DB_(Equipment_[0-9]{3}|Dragons_[0-9]{3}|Resources_v1|Progress_v1|Quest_v1|Research_v1|Nest_v1|LocalLottery_v1|Characters_v1)$/.test(doc.key) && !(characterSnapshot && (doc.key === DB_PROFILE || doc.key === DB_LOADOUT))) ||
                keys.indexOf(doc.key) >= 0 || typeof doc.json !== "string" || dbUtf8Bytes(doc.json) > 8192)
                return dbFail("INVALID_LOCAL_DOCUMENT");
            var value = dbParse(doc.json, null);
            if (!value || typeof value !== "object" || Array.isArray(value)) return dbFail("INVALID_LOCAL_DOCUMENT");
            keys.push(doc.key); writes[doc.key] = doc.json;
        }
        var stored = characterSnapshot ? dbRead(null) : keys.length ? dbRead(keys) : { Data: {} };
        if (characterSnapshot) {
            if (!writes[DB_PROFILE] || !writes[DB_LOADOUT] || !writes[DB_CHARACTERS]) return dbFail("INVALID_CHARACTER_SNAPSHOT");
            // A lost response can be acknowledged by comparing final values, without a journal write.
            if (keys.every(function (key) { return dbValue(stored, key) === writes[key]; }) && dbGetCurrency("GD") === args.gold)
                return dbCharacterSnapshotResult(writes, args.gold);
        }
        for (i = 0; i < args.documents.length; i++) {
            var current = args.documents[i];
            if (dbValue(stored, current.key) !== current.before) return dbFail("LOCAL_STATE_CONFLICT");
            if (current.key === DB_CHARACTERS) {
                var trainingGold = dbCharacterTrainingCost(dbParse(current.before, null), dbParse(current.json, null));
                if (trainingGold === null || args.characterTrainingGold !== trainingGold) return dbFail("INVALID_LOCAL_DOCUMENT", "Character ownership is immutable; training rules and cost must match.");
                if ((args.documents.length === 1 || characterSnapshot && args.documents.every(function (d) { return [DB_PROFILE, DB_LOADOUT, DB_CHARACTERS].indexOf(d.key) >= 0; })) && args.gold !== args.expectedGold - trainingGold)
                    return dbFail("INVALID_LOCAL_STATE", "Training-only saves must deduct the exact approved gold cost.");
            }
            if (!dbLocalCatalogDocument(current.key, dbParse(current.json, null), dbParse(current.before, null)))
                return dbFail("UNKNOWN_CATALOG_ITEM", "An inventory item is missing from the approved master data.");
        }
        if (characterSnapshot) {
            var validation = dbValidateCharacterSnapshot(stored, writes);
            if (validation) return validation;
        }
        if (dbGetCurrency("GD") !== args.expectedGold) return dbFail("LOCAL_CURRENCY_CONFLICT");
        if (characterSnapshot && args.gold === args.expectedGold) {
            var changed = {};
            keys.forEach(function (key) { if (dbValue(stored, key) !== writes[key]) changed[key] = writes[key]; });
            if (Object.keys(changed).length) server.UpdateUserReadOnlyData({ PlayFabId: currentPlayerId, Data: changed, Permission: "Private" });
            return dbCharacterSnapshotResult(writes, args.gold);
        }
        return dbExecute(args.requestId, writes, "GD", args.gold - args.expectedGold,
            { ok: true, code: "LOCAL_STATE_SAVED" });
    });
 }
handlers.DB_CommitLocalState = function (args) { return dbCommitLocalState(args, false); };
handlers.DB_SaveCharacterState = function (args) { return dbCommitLocalState(args, true); };
var MAX_CURRENCY = 2147483647;
var MAX_BATCH_ATTEMPTS = 500;
var CLASS_IDS = ["warrior", "archer", "wizard", "priest"];
var CHARACTER_UNLOCK_GOLD = 5000;
var ENHANCE_GRADES = ["D", "C", "B", "A", "S"];
var ENHANCE_BASE_CHANCE = [100, 75, 50, 25, 1];
var ENHANCE_OPTION_INCREASE = [1, 2, 3, 4, 5];
var ENHANCE_OPTION_CAP = [20, 40, 60, 100, null];
var ENHANCE_LEVEL_CAP = [10, 20, 30, 50, null];
var DRAGON_GROWTH_LEVEL_CAP = [15, 30, 50, 70, 100];

function dbSafeInteger(value) {
    return typeof value === "number" && isFinite(value) &&
        Math.floor(value) === value && Math.abs(value) <= 9007199254740991;
}

function dbFail(code, message) {
    return { ok: false, code: code, message: message };
}

function dbParse(value, fallback) {
    if (!value) return fallback;
    try { return JSON.parse(value); } catch (e) { throw new Error("CORRUPT_PLAYER_DATA"); }
}

function dbValue(result, key) {
    return result && result.Data && result.Data[key] ? result.Data[key].Value : null;
}

function dbRead(keys) {
    return server.GetUserReadOnlyData({ PlayFabId: currentPlayerId, Keys: keys });
}

function dbReadTransaction() {
    var result = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [DB_TRANSACTION] });
    var transaction = dbParse(dbValue(result, DB_TRANSACTION), { pending: null, recent: [] });
    if (transaction.pending && transaction.pending.payloadParts !== undefined) {
        if (!dbSafeInteger(transaction.pending.payloadParts) || transaction.pending.payloadParts < 1 || transaction.pending.payloadParts > 1000)
            throw new Error("TRANSACTION_PAYLOAD_FORMAT");
        var encoding = transaction.pending.payloadEncoding;
        if (encoding !== undefined && encoding !== "json-v1") throw new Error("TRANSACTION_PAYLOAD_FORMAT");
        var text = "";
        for (var i = 0; i < transaction.pending.payloadParts; i++) {
            var key = "DB_TransactionPayload_" + ("000" + i).slice(-3);
            var part = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [key] });
            var value = dbValue(part, key);
            if (typeof value !== "string") throw new Error("TRANSACTION_PAYLOAD_MISSING");
            if (encoding === "json-v1") {
                var document = dbParse(value, null);
                if (!document || document.schemaVersion !== 1 || typeof document.text !== "string")
                    throw new Error("TRANSACTION_PAYLOAD_FORMAT");
                value = document.text;
            }
            // Missing encoding identifies the original raw-fragment format.
            text += value;
        }
        transaction.pending.writes = dbParse(text, null);
        if (!transaction.pending.writes || typeof transaction.pending.writes !== "object" || Array.isArray(transaction.pending.writes))
            throw new Error("TRANSACTION_PAYLOAD_FORMAT");
    }
    return transaction;
}

function dbWriteTransaction(transaction) {
    if (transaction.pending && transaction.pending.writes && !transaction.pending.payloadParts &&
        dbUtf8Bytes(JSON.stringify(transaction)) > 6000) {
        var chunks = dbUtf8Chunks(JSON.stringify(transaction.pending.writes), 6000, true);
        if (chunks.length > 1000) throw new Error("TRANSACTION_PAYLOAD_BUDGET");
        // Publish the journal pointer only after all payload parts have been stored.
        for (var i = 0; i < chunks.length; i++) {
            var data = {}; data["DB_TransactionPayload_" + ("000" + i).slice(-3)] = chunks[i];
            server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: data });
        }
        transaction.pending.payloadParts = chunks.length;
        transaction.pending.payloadEncoding = "json-v1";
    }
    var stored = JSON.parse(JSON.stringify(transaction));
    if (stored.pending && stored.pending.payloadParts) delete stored.pending.writes;
    var values = {};
    values[DB_TRANSACTION] = JSON.stringify(stored);
    server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: values });
}

function dbUtf8Bytes(text) {
    var bytes = 0;
    for (var i = 0; i < text.length; i++) {
        var c = text.charCodeAt(i);
        if (c < 128) bytes++; else if (c < 2048) bytes += 2;
        else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < text.length && text.charCodeAt(i + 1) >= 0xDC00 && text.charCodeAt(i + 1) <= 0xDFFF) { bytes += 4; i++; }
        else bytes += 3;
    }
    return bytes;
}
function dbUtf8Chunks(text, limit, jsonPayload) {
    // Include wrapper and JSON escaping in the stored-byte budget, not only raw text.
    var overhead = jsonPayload ? dbUtf8Bytes(JSON.stringify({ schemaVersion: 1, text: "" })) : 0;
    var parts = [], start = 0, bytes = overhead;
    function emit(end) {
        var value = text.slice(start, end);
        parts.push(jsonPayload ? JSON.stringify({ schemaVersion: 1, text: value }) : value);
    }
    for (var i = 0; i < text.length; i++) {
        var c = text.charCodeAt(i), width = 1;
        var size = c < 128 ? 1 : c < 2048 ? 2 : 3;
        if (c >= 0xD800 && c <= 0xDBFF && i + 1 < text.length && text.charCodeAt(i + 1) >= 0xDC00 && text.charCodeAt(i + 1) <= 0xDFFF) { size = 4; width = 2; }
        if (jsonPayload) {
            if (c === 34 || c === 92) size = 2;
            else if (c < 32) size = c === 8 || c === 9 || c === 10 || c === 12 || c === 13 ? 2 : 6;
            else if (width === 1 && c >= 0xD800 && c <= 0xDFFF) size = 6;
        }
        if (overhead + size > limit) throw new Error("TRANSACTION_PAYLOAD_BUDGET");
        if (bytes + size > limit) { emit(i); start = i; bytes = overhead; }
        bytes += size; i += width - 1;
    }
    if (start < text.length) emit(text.length);
    return parts;
}

function dbGetCurrency(code) {
    var inventory = server.GetUserInventory({ PlayFabId: currentPlayerId });
    var value = inventory.VirtualCurrency && inventory.VirtualCurrency[code];
    return value === undefined || value === null ? 0 : value;
}

function dbCheckRequestId(value) {
    return typeof value === "string" && /^[A-Za-z0-9_-]{8,80}$/.test(value);
}

function dbRecent(transaction, requestId) {
    for (var i = 0; i < transaction.recent.length; i++) {
        if (transaction.recent[i].i === requestId) return transaction.recent[i];
    }
    return null;
}

function dbAlreadyApplied(receipt) {
    var result = { ok: true, code: receipt.c, reloadRequired: true, changes: [], balances: [] };
    if (receipt.response) {
        result.attemptResults = receipt.response.attemptResults;
        result.attempted = receipt.response.attempted;
        result.succeeded = receipt.response.succeeded;
        result.stoppedBy = receipt.response.stoppedBy;
    }
    return result;
}

function dbApplyCurrency(pending) {
    if (pending.currencies) {
        for (var step = 0; step < pending.currencies.length; step++) dbApplyCurrency(pending.currencies[step]);
        return;
    }
    if (!pending.currency || pending.delta === 0) return pending.preBalance;
    var balance = dbGetCurrency(pending.currency);
    if (balance === pending.nextBalance) return balance;
    if (balance !== pending.preBalance) throw new Error("CURRENCY_RECONCILIATION_REQUIRED");
    var request = {
        PlayFabId: currentPlayerId,
        VirtualCurrency: pending.currency,
        Amount: Math.abs(pending.delta)
    };
    var result = pending.delta > 0 ?
        server.AddUserVirtualCurrency(request) : server.SubtractUserVirtualCurrency(request);
    if (result.Balance !== pending.nextBalance)
        throw new Error("CURRENCY_RECONCILIATION_REQUIRED");
    return result.Balance;
}

function dbApplyDocuments(pending) {
    var keys = [];
    for (var key in pending.writes) {
        if (pending.writes.hasOwnProperty(key)) keys.push(key);
    }
    if (keys.length === 0) return;
    var current = dbRead(keys);
    var differs = false;
    for (var i = 0; i < keys.length; i++) {
        if (dbValue(current, keys[i]) !== pending.writes[keys[i]]) differs = true;
    }
    if (differs) server.UpdateUserReadOnlyData({
        PlayFabId: currentPlayerId,
        Data: pending.writes,
        Permission: "Private"
    });
}

function dbResume(transaction) {
    var pending = transaction.pending;
    if (!pending) throw new Error("NO_PENDING_TRANSACTION");
    if (pending.phase === "prepared") {
        dbApplyCurrency(pending);
        pending.phase = "currency_applied";
        // A no-currency operation needs no intermediate currency checkpoint.
        if (pending.currency && pending.delta !== 0 || pending.currencies && pending.currencies.some(function (step) { return step.currency && step.delta !== 0; }))
            dbWriteTransaction(transaction);
    }
    if (pending.phase === "currency_applied") {
        dbApplyDocuments(pending);
        pending.phase = "data_applied";
        // Document writes are idempotent. If completion fails, the durable
        // prepared/currency_applied journal can safely recheck them on recovery.
    }
    if (pending.phase === "data_applied") {
        // Shop receipts outlive the rolling transaction cache. Recovery and
        // acknowledgment must never recreate a charge, draw or reward.
        if (pending.shopProof) {
            var proofData = {}; proofData[pending.shopProof.key] = pending.shopProof.json;
            server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: proofData });
        }
        if (pending.shopReceipt) {
            var shopReceiptData = {};
            shopReceiptData[pending.shopReceipt.key] = JSON.stringify({ schemaVersion: 1,
                signature: pending.shopReceipt.signature, result: pending.response.shopResult, acknowledged: false });
            server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: shopReceiptData });
        }
        if (pending.shopAcknowledge) {
            var acknowledgedData = {};
            acknowledgedData[pending.shopAcknowledge.key] = pending.shopAcknowledge.json;
            server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: acknowledgedData });
        }
        if (pending.developerReceipt) {
            var grantReceipt = {};
            grantReceipt["DB_DeveloperGrant_" + pending.requestId] = JSON.stringify(pending.developerReceipt);
            server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: grantReceipt });
        }
        var response = pending.response;
        response.changes = [];
        for (var key in pending.writes) if (pending.writes.hasOwnProperty(key))
            response.changes.push({ key: key, json: pending.writes[key] });
        response.balances = pending.currencies ? pending.currencies.map(function (step) { return { code: step.currency, value: step.nextBalance }; }) : pending.currency ?
            [{ code: pending.currency, value: pending.nextBalance }] : [];
        // Keep only the newest detailed batch receipt to bound journal size.
        for (var receiptIndex = 0; receiptIndex < transaction.recent.length; receiptIndex++)
            delete transaction.recent[receiptIndex].response;
        var receipt = { i: pending.requestId, c: response.code };
        if (response.attemptResults) receipt.response = { attemptResults: response.attemptResults,
            attempted: response.attempted, succeeded: response.succeeded, stoppedBy: response.stoppedBy };
        transaction.recent.unshift(receipt);
        if (transaction.recent.length > 32) transaction.recent.length = 32;
        transaction.pending = null;
        dbWriteTransaction(transaction);
        return response;
    }
    throw new Error("UNKNOWN_TRANSACTION_PHASE");
}

function dbExecute(requestId, writes, currency, delta, response, developerReceipt) {
    if (!dbCheckRequestId(requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
    var transaction = dbReadTransaction();
    var previous = dbRecent(transaction, requestId);
    if (previous) return dbAlreadyApplied(previous);
    if (transaction.pending) {
        if (transaction.pending.requestId !== requestId)
            return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
        return dbResume(transaction);
    }
    var before = currency ? dbGetCurrency(currency) : 0;
    var after = before + delta;
    if (!dbSafeInteger(after) || after < 0 || after > MAX_CURRENCY)
        return dbFail("CURRENCY_OUT_OF_RANGE", "Currency balance would be out of range.");
    if (!dbSafeInteger(delta))
        return dbFail("INVALID_CURRENCY_DELTA", "Currency delta is invalid.");
    var summary = {};
    for (var property in response) {
        if (response.hasOwnProperty(property) && property !== "changes" && property !== "balances")
            summary[property] = response[property];
    }
    transaction.pending = {
        requestId: requestId,
        phase: "prepared",
        currency: currency,
        delta: delta,
        preBalance: before,
        nextBalance: after,
        writes: writes,
        response: summary,
        developerReceipt: developerReceipt
    };
    dbWriteTransaction(transaction);
    return dbResume(transaction);
}

function dbCall(fn) {
    try { return JSON.stringify(fn()); }
    catch (error) {
        var message = error && error.message ? error.message : "SERVER_ERROR";
        var apiError = error && error.apiErrorInfo;
        log.error("DragonBreeder command failed", { code: message,
            errorName: error && error.name, stack: error && error.stack,
            apiError: apiError && apiError.error, apiErrorCode: apiError && apiError.errorCode,
            apiErrorMessage: apiError && apiError.errorMessage });
        if (apiError && (apiError.code === 429 || apiError.error === "DataUpdateRateExceeded" || apiError.error === "APIClientRequestRateLimitExceeded"))
            return JSON.stringify({ ok: false, code: "RATE_LIMITED", message: "PlayFab data update rate limited; retry the same request after the indicated delay.",
                retryAfterSeconds: typeof apiError.retryAfterSeconds === "number" ? apiError.retryAfterSeconds : 3 });
        return JSON.stringify(dbFail(message, "Command could not be completed. Retry with the same request ID."));
    }
}

function dbNewDragonId(requestId) {
    return "starter_fire_" + currentPlayerId + "_" + requestId;
}

handlers.DB_CreateProfile = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        if (CLASS_IDS.indexOf(args.classId) < 0) return dbFail("INVALID_CLASS", "Unknown class.");
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId)
                return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
            return dbResume(transaction);
        }
        var existing = dbRead([DB_PROFILE]);
        if (dbValue(existing, DB_PROFILE))
            return dbFail("PROFILE_EXISTS", "Profile already exists.");
        var account = server.GetUserAccountInfo({ PlayFabId: currentPlayerId });
        var titleInfo = account.UserInfo && account.UserInfo.TitleInfo;
        if (!titleInfo || !titleInfo.DisplayName)
            return dbFail("DISPLAY_NAME_REQUIRED", "Set the PlayFab display name first.");

        var classId = args.classId;
        var dragonId = dbNewDragonId(args.requestId);
        var now = new Date().toISOString();
        var docs = {};
        docs[DB_PROFILE] = JSON.stringify({ schemaVersion: 1, createdAtUtc: now, activeClassId: classId });
        docs[DB_CHARACTERS] = JSON.stringify({ schemaVersion: 1, entries: [
            { classId: classId, attackMasteryLevel: "0", hpMasteryLevel: "0" }
        ] });
        docs[DB_DRAGONS_0] = JSON.stringify({ schemaVersion: 1, items: [
            { instanceId: dragonId, speciesId: "fire", grade: "D", level: "1", skillIds: ["fire"], investedGold: "0", locked: false }
        ] });
        docs[DB_LOADOUT] = JSON.stringify({ schemaVersion: 1, entries: [
            { classId: classId, equipmentIds: [null, null, null, null, null, null, null, null], dragonIds: [dragonId, null, null] }
        ] });
        docs[DB_RESOURCES] = JSON.stringify({ schemaVersion: 1, eggs: [], minerals: [], scrollFragments: [] });
        docs[DB_PROGRESS] = JSON.stringify({ schemaVersion: 1, unlockedRegionId: "D", research: [], codex: [], pity: [] });
        docs[DB_QUEST] = JSON.stringify({ schemaVersion: 1, dispatchSlots: [null, null, null, null, null, null] });
        var changes = [];
        for (var key in docs) if (docs.hasOwnProperty(key)) changes.push({ key: key, json: docs[key] });
        return dbExecute(args.requestId, docs, null, 0,
            { ok: true, code: "PROFILE_CREATED", changes: changes, displayName: titleInfo.DisplayName });
    });
};

handlers.DB_UnlockCharacter = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID");
        if (CLASS_IDS.indexOf(args.classId) < 0) return dbFail("INVALID_CLASS", "캐릭터 정보를 확인해 주세요.");
        var transaction = dbReadTransaction(), previous = dbRecent(transaction, args.requestId);
        if (previous) {
            var recorded = dbParse(dbValue(dbRead([DB_CHARACTERS]), DB_CHARACTERS), null);
            if (previous.c !== "CHARACTER_UNLOCKED" || !recorded || !recorded.entries ||
                !recorded.entries.some(function (entry) { return entry && entry.classId === args.classId; }))
                return dbFail("REQUEST_ID_CONFLICT", "거래 정보가 일치하지 않습니다.");
            return dbAlreadyApplied(previous);
        }
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId) return dbFail("TRANSACTION_PENDING", "이전 거래를 복구하고 있습니다.");
            if (transaction.pending.response.code !== "CHARACTER_UNLOCKED" || transaction.pending.response.unlockedClassId !== args.classId)
                return dbFail("REQUEST_ID_CONFLICT", "거래 정보가 일치하지 않습니다.");
            return dbResume(transaction);
        }
        var stored = dbRead([DB_PROFILE, DB_CHARACTERS, DB_LOADOUT]);
        if (!dbValue(stored, DB_PROFILE)) return dbFail("PROFILE_REQUIRED", "계정 정보를 먼저 불러와 주세요.");
        var characters = dbParse(dbValue(stored, DB_CHARACTERS), null), loadout = dbParse(dbValue(stored, DB_LOADOUT), null);
        if (!characters || characters.schemaVersion !== 1 || !Array.isArray(characters.entries) ||
            !loadout || loadout.schemaVersion !== 1 || !Array.isArray(loadout.entries)) throw new Error("CORRUPT_PLAYER_DATA");
        var owned = characters.entries.some(function (entry) { return entry && entry.classId === args.classId; });
        if (owned) return { ok: true, code: "CHARACTER_ALREADY_OWNED", changes: [
            { key: DB_CHARACTERS, json: dbValue(stored, DB_CHARACTERS) }, { key: DB_LOADOUT, json: dbValue(stored, DB_LOADOUT) }
        ], balances: [{ code: "GD", value: dbGetCurrency("GD") }] };
        if (dbGetCurrency("GD") < CHARACTER_UNLOCK_GOLD) return dbFail("INSUFFICIENT_CURRENCY", "골드가 부족합니다.");
        if (loadout.entries.some(function (entry) { return entry && entry.classId === args.classId; })) throw new Error("CORRUPT_PLAYER_DATA");
        characters.entries.push({ classId: args.classId, attackMasteryLevel: "0", hpMasteryLevel: "0" });
        loadout.entries.push({ classId: args.classId, equipmentIds: [null,null,null,null,null,null,null,null], dragonIds: [null,null,null] });
        var writes = {}; writes[DB_CHARACTERS] = JSON.stringify(characters); writes[DB_LOADOUT] = JSON.stringify(loadout);
        return dbExecute(args.requestId, writes, "GD", -CHARACTER_UNLOCK_GOLD, { ok: true, code: "CHARACTER_UNLOCKED", unlockedClassId: args.classId });
    });
};

handlers.DB_SetActiveClass = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        if (CLASS_IDS.indexOf(args.classId) < 0) return dbFail("INVALID_CLASS", "Unknown class.");
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId)
                return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
            return dbResume(transaction);
        }
        var stored = dbRead([DB_PROFILE, DB_CHARACTERS]);
        var profile = dbParse(dbValue(stored, DB_PROFILE), null);
        var characters = dbParse(dbValue(stored, DB_CHARACTERS), null);
        if (!profile || !characters) return dbFail("PROFILE_MISSING", "Profile is not initialized.");
        if (!Array.isArray(characters.entries) || characters.schemaVersion !== 1 ||
            profile.schemaVersion !== 1 || CLASS_IDS.indexOf(profile.activeClassId) < 0)
            return dbFail("CORRUPT_PLAYER_DATA", "Invalid DB_Profile_v1 or DB_Characters_v1 structure.");
        var seenClasses = {};
        for (var entryIndex = 0; entryIndex < characters.entries.length; entryIndex++) {
            var entry = characters.entries[entryIndex];
            if (!entry || CLASS_IDS.indexOf(entry.classId) < 0 || seenClasses[entry.classId])
                return dbFail("CORRUPT_PLAYER_DATA", "DB_Characters_v1 contains an invalid or duplicate classId; priest is the valid priest ID.");
            seenClasses[entry.classId] = true;
        }
        if (!seenClasses[profile.activeClassId])
            return dbFail("CORRUPT_PLAYER_DATA", "DB_Profile_v1.activeClassId is missing from DB_Characters_v1.");
        var owned = false;
        for (var i = 0; i < characters.entries.length; i++)
            if (characters.entries[i].classId === args.classId) owned = true;
        if (!owned) return dbFail("CLASS_NOT_OWNED", "Class is not owned.");
        profile.activeClassId = args.classId;
        var json = JSON.stringify(profile);
        var writes = {};
        writes[DB_PROFILE] = json;
        return dbExecute(args.requestId, writes, null, 0,
            { ok: true, code: "CLASS_SELECTED", changes: [{ key: DB_PROFILE, json: json }] });
    });
};

handlers.DB_SetLoadoutSlot = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        var isEquipment = args.kind === "equipment";
        if ((!isEquipment && args.kind !== "dragon") || !dbSafeInteger(args.slotIndex) ||
            args.slotIndex < 0 || args.slotIndex >= (isEquipment ? 8 : 3))
            return dbFail("INVALID_LOADOUT_SLOT", "Invalid loadout slot.");
        var instanceId = args.instanceId || null;
        if (instanceId !== null && (typeof instanceId !== "string" || instanceId.length < 8 ||
            typeof args.pageKey !== "string" ||
            !(isEquipment ? /^DB_Equipment_[0-9]{3}$/ : /^DB_Dragons_[0-9]{3}$/).test(args.pageKey)))
            return dbFail("INVALID_ITEM", "Invalid item reference.");
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId)
                return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
            return dbResume(transaction);
        }
        var stored = dbRead(instanceId ? [DB_PROFILE, DB_LOADOUT, args.pageKey] : [DB_PROFILE, DB_LOADOUT]);
        var profile = dbParse(dbValue(stored, DB_PROFILE), null);
        var loadout = dbParse(dbValue(stored, DB_LOADOUT), null);
        if (!profile || !loadout || !loadout.entries)
            return dbFail("PLAYER_DATA_MISSING", "Loadout is missing.");
        var entry = null;
        for (var i = 0; i < loadout.entries.length; i++)
            if (loadout.entries[i] && loadout.entries[i].classId === profile.activeClassId)
                entry = loadout.entries[i];
        if (!entry) return dbFail("LOADOUT_NOT_FOUND", "Active class loadout is missing.");
        var slots = isEquipment ? entry.equipmentIds : entry.dragonIds;
        if (!slots || slots.length !== (isEquipment ? 8 : 3))
            return dbFail("CORRUPT_PLAYER_DATA", "Loadout slots are invalid.");
        if (instanceId !== null) {
            var page = dbParse(dbValue(stored, args.pageKey), null);
            if (!page || !page.items) return dbFail("ITEM_NOT_FOUND", "Item page is missing.");
            var item = null;
            for (var j = 0; j < page.items.length; j++)
                if (page.items[j] && page.items[j].instanceId === instanceId) item = page.items[j];
            if (!item) return dbFail("ITEM_NOT_FOUND", "Item is not owned.");
            var slotNames = ["Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand"];
            var itemSlot = String(item.equipmentSlot).toLowerCase();
            if (itemSlot === "head") itemSlot = "helmet";
            if (isEquipment && itemSlot !== slotNames[args.slotIndex].toLowerCase())
                return dbFail("SLOT_MISMATCH", "Equipment type does not match slot.");
            for (var k = 0; k < slots.length; k++)
                if (k !== args.slotIndex && slots[k] === instanceId)
                    return dbFail("ALREADY_EQUIPPED", "Item is already in another slot.");
        }
        slots[args.slotIndex] = instanceId;
        var json = JSON.stringify(loadout);
        var writes = {};
        writes[DB_LOADOUT] = json;
        return dbExecute(args.requestId, writes, null, 0,
            { ok: true, code: "LOADOUT_UPDATED", changes: [{ key: DB_LOADOUT, json: json }] });
    });
};

// The selected loadout is previewed locally and committed when the picker closes.
// Validate every change before writing the loadout as one journaled transaction.
handlers.DB_SetLoadoutSlots = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        if (!Array.isArray(args.expectedEquipmentIds) || args.expectedEquipmentIds.length !== 8 ||
            !Array.isArray(args.expectedDragonIds) || args.expectedDragonIds.length !== 3 ||
            !Array.isArray(args.changes) || args.changes.length < 1 || args.changes.length > 11)
            return dbFail("INVALID_LOADOUT", "Invalid loadout changes.");
        var seenSlots = {};
        var keys = [DB_PROFILE, DB_LOADOUT];
        for (var i = 0; i < args.changes.length; i++) {
            var change = args.changes[i];
            if (!change || (change.kind !== "equipment" && change.kind !== "dragon") ||
                !dbSafeInteger(change.slotIndex) || change.slotIndex < 0 ||
                change.slotIndex >= (change.kind === "equipment" ? 8 : 3))
                return dbFail("INVALID_LOADOUT_SLOT", "Invalid loadout slot.");
            var slotKey = change.kind + ":" + change.slotIndex;
            if (seenSlots[slotKey]) return dbFail("DUPLICATE_SLOT", "Slot was supplied more than once.");
            seenSlots[slotKey] = true;
            if (change.instanceId !== null && change.instanceId !== undefined) {
                if (typeof change.instanceId !== "string" || change.instanceId.length < 8 ||
                    typeof change.pageKey !== "string" ||
                    !(change.kind === "equipment" ? /^DB_Equipment_[0-9]{3}$/ :
                        /^DB_Dragons_[0-9]{3}$/).test(change.pageKey))
                    return dbFail("INVALID_ITEM", "Invalid item reference.");
                if (keys.indexOf(change.pageKey) < 0) keys.push(change.pageKey);
            }
        }
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId)
                return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
            return dbResume(transaction);
        }
        var stored = dbRead(keys);
        var profile = dbParse(dbValue(stored, DB_PROFILE), null);
        var loadout = dbParse(dbValue(stored, DB_LOADOUT), null);
        if (!profile || !loadout || !loadout.entries)
            return dbFail("PLAYER_DATA_MISSING", "Loadout is missing.");
        var entry = null;
        for (i = 0; i < loadout.entries.length; i++)
            if (loadout.entries[i] && loadout.entries[i].classId === profile.activeClassId)
                entry = loadout.entries[i];
        if (!entry || !entry.equipmentIds || entry.equipmentIds.length !== 8 ||
            !entry.dragonIds || entry.dragonIds.length !== 3)
            return dbFail("LOADOUT_NOT_FOUND", "Active class loadout is missing.");
        for (i = 0; i < 8; i++)
            if ((entry.equipmentIds[i] || null) !== (args.expectedEquipmentIds[i] || null))
                return dbFail("LOADOUT_CONFLICT", "Equipment changed on another device.");
        for (i = 0; i < 3; i++)
            if ((entry.dragonIds[i] || null) !== (args.expectedDragonIds[i] || null))
                return dbFail("LOADOUT_CONFLICT", "Dragons changed on another device.");

        var equipmentTypes = {
            helmet: ["Helmet", "Helmet", "warrior|archer"], hat: ["Hat", "Helmet", "wizard|priest"],
            armor: ["Armor", "Armor", "all"], sword: ["Sword", "Weapon", "warrior"],
            bow: ["Bow", "Weapon", "archer"], staff: ["Staff", "Weapon", "priest"],
            wand: ["Wand", "Weapon", "wizard"], shield: ["Shield", "Offhand", "warrior"],
            arrow: ["Arrow", "Offhand", "archer"], arrows: ["Arrow", "Offhand", "archer"],
            magicbook: ["MagicBook", "Offhand", "priest"], magicorb: ["MagicOrb", "Offhand", "wizard"],
            gloves: ["Gloves", "Gloves", "all"], boots: ["Boots", "Boots", "all"],
            necklace: ["Necklace", "Necklace", "all"], ring: ["Ring", "Ring", "all"]
        };
        var pages = {};
        var writes = {};
        for (i = 0; i < args.changes.length; i++) {
            change = args.changes[i];
            var slots = change.kind === "equipment" ? entry.equipmentIds : entry.dragonIds;
            var id = change.instanceId === undefined ? null : change.instanceId;
            if (id !== null) {
                var page = pages[change.pageKey];
                if (!page) {
                    page = dbParse(dbValue(stored, change.pageKey), null);
                    if (!page || !Array.isArray(page.items))
                        return dbFail("ITEM_NOT_FOUND", "Item page is missing.");
                    pages[change.pageKey] = page;
                }
                var item = null;
                for (var j = 0; j < page.items.length; j++)
                    if (page.items[j] && page.items[j].instanceId === id) item = page.items[j];
                if (!item) return dbFail("ITEM_NOT_FOUND", "Item is not owned.");
                if (change.kind === "equipment") {
                    var definition = equipmentTypes[String(item.itemType).toLowerCase()];
                    var slotNames = ["Weapon", "Helmet", "Gloves", "Boots", "Necklace", "Armor", "Ring", "Offhand"];
                    var ownedSlot = String(item.equipmentSlot).toLowerCase();
                    if (ownedSlot === "head") ownedSlot = "helmet";
                    if (!definition || ENHANCE_GRADES.indexOf(String(item.grade).toUpperCase()) < 0 ||
                        definition[1] !== slotNames[change.slotIndex] ||
                        ownedSlot !== definition[1].toLowerCase() ||
                        (definition[2] !== "all" && definition[2].split("|").indexOf(profile.activeClassId) < 0))
                        return dbFail("SLOT_MISMATCH", "Equipment does not match master type, grade, slot, or class.");
                    if (item.itemType !== definition[0] || item.equipmentSlot !== definition[1]) {
                        item.itemType = definition[0];
                        item.equipmentSlot = definition[1];
                        writes[change.pageKey] = JSON.stringify(page);
                    }
                }
            }
            slots[change.slotIndex] = id;
        }
        for (var kindIndex = 0; kindIndex < 2; kindIndex++) {
            var finalSlots = kindIndex === 0 ? entry.equipmentIds : entry.dragonIds;
            var seenIds = {};
            for (i = 0; i < finalSlots.length; i++) {
                id = finalSlots[i];
                if (id === null || id === undefined) continue;
                if (seenIds[id]) return dbFail("ALREADY_EQUIPPED", "Item is in more than one slot.");
                seenIds[id] = true;
            }
        }
        var json = JSON.stringify(loadout);
        writes[DB_LOADOUT] = json;
        return dbExecute(args.requestId, writes, null, 0,
            { ok: true, code: "LOADOUT_UPDATED" });
    });
};

handlers.DB_ResumeTransaction = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (!transaction.pending || transaction.pending.requestId !== args.requestId)
            return dbFail("TRANSACTION_NOT_FOUND", "No matching pending transaction.");
        return dbResume(transaction);
    });
};

handlers.DB_RecoverPending = function () {
    return dbCall(function () {
        var transaction = dbReadTransaction();
        if (!transaction.pending)
            return dbFail("NO_PENDING_TRANSACTION", "No pending transaction.");
        return dbResume(transaction);
    });
};

function dbEnhanceFinished(item, gradeIndex) {
    if (ENHANCE_LEVEL_CAP[gradeIndex] !== null &&
        Number(item.enhancementLevel) >= ENHANCE_LEVEL_CAP[gradeIndex]) return true;
    if (ENHANCE_OPTION_CAP[gradeIndex] === null) return false;
    var numeric = 0;
    for (var i = 0; i < item.options.length; i++) {
        if (item.options[i].value === null || item.options[i].value === undefined) continue;
        numeric++;
        if (Number(item.options[i].value) < ENHANCE_OPTION_CAP[gradeIndex]) return false;
    }
    return true;
}

function dbSalePrice(grade) {
    return Object.prototype.hasOwnProperty.call(DB_EQUIPMENT_SELL_PRICES, grade)
        ? DB_EQUIPMENT_SELL_PRICES[grade] : null;
}

function dbResourceSale(resources, selection) {
    var total = 0;
    for (var i = 0; i < selection.length; i++) {
        var selected = selection[i], stacks = resources && resources[selected.field];
        if (!Array.isArray(stacks))
            return dbFail("RESOURCE_STOCK_CHANGED", "판매할 알 또는 광물의 보유 수량을 확인할 수 없습니다.");
        var remaining = selected.quantity;
        for (var j = 0; j < stacks.length && remaining > 0; j++) {
            var stack = stacks[j];
            if (!stack || stack.grade !== selected.grade || (stack.resourceId || "") !== selected.resourceId) continue;
            if (!dbSafeInteger(stack.quantity) || stack.quantity < 0 || stack.quantity > MAX_CURRENCY)
                return dbFail("CORRUPT_PLAYER_DATA", "판매할 알 또는 광물의 보유 수량이 올바르지 않습니다.");
            var quantity = Math.min(remaining, stack.quantity);
            stack.quantity -= quantity;
            remaining -= quantity;
        }
        if (remaining > 0)
            return dbFail("RESOURCE_STOCK_CHANGED", "판매할 알 또는 광물의 보유 수량이 변경되었습니다.");
        total += selected.unitGold * selected.quantity;
    }
    return { ok: true, total: total };
}

function dbInventorySale(args, commit) {
    if (!Array.isArray(args.items) || args.items.length === 0)
        return dbFail("INVALID_SALE_SELECTION", "판매할 아이템을 다시 선택해 주세요.");
    if (typeof DB_EQUIPMENT_SELL_PRICES === "undefined")
        return dbFail("SALE_PRICE_UNAVAILABLE", "판매 가격표를 불러오지 못했습니다.");

    var equipmentPages = [], selection = Object.create(null), ids = Object.create(null), equipmentCount = 0;
    var resourceSelection = [], resourceKeys = Object.create(null);
    for (var i = 0; i < args.items.length; i++) {
        var selected = args.items[i];
        if (!selected)
            return dbFail("INVALID_SALE_SELECTION", "판매할 아이템을 다시 선택해 주세요.");
        if (selected.kind === "egg" || selected.kind === "mineral") {
            var field = selected.kind === "egg" ? "eggs" : "minerals";
            if (typeof selected.grade !== "string" || typeof selected.resourceId !== "string" ||
                !dbSafeInteger(selected.quantity) || selected.quantity <= 0 || selected.quantity > MAX_CURRENCY)
                return dbFail("INVALID_SALE_SELECTION", "판매할 알 또는 광물의 수량을 다시 선택해 주세요.");
            var resourceKey = JSON.stringify([field, selected.grade, selected.resourceId]);
            var unitPrices = dbSalePrice(selected.grade);
            if (resourceKeys[resourceKey])
                return dbFail("INVALID_SALE_SELECTION", "같은 알 또는 광물 스택이 중복 선택되었습니다.");
            if (!unitPrices)
                return dbFail("SALE_PRICE_UNAVAILABLE", "해당 등급의 판매가를 확인할 수 없습니다.");
            resourceKeys[resourceKey] = true;
            resourceSelection.push({ field: field, grade: selected.grade, resourceId: selected.resourceId,
                quantity: selected.quantity, unitGold: unitPrices[0] });
            continue;
        }
        if ((selected.kind !== undefined && selected.kind !== "equipment") ||
            typeof selected.pageKey !== "string" || !/^DB_Equipment_[0-9]{3}$/.test(selected.pageKey) ||
            typeof selected.instanceId !== "string" || !selected.instanceId || ids[selected.instanceId])
            return dbFail("INVALID_SALE_SELECTION", "판매할 장비를 다시 선택해 주세요.");
        ids[selected.instanceId] = true;
        if (++equipmentCount > 500)
            return dbFail("INVALID_SALE_SELECTION", "판매할 장비를 다시 선택해 주세요.");
        if (!selection[selected.pageKey]) {
            selection[selected.pageKey] = Object.create(null);
            equipmentPages.push(selected.pageKey);
        }
        selection[selected.pageKey][selected.instanceId] = true;
    }
    var keys = equipmentPages.slice();
    if (equipmentCount) keys.push(DB_LOADOUT);
    if (resourceSelection.length) keys.push(DB_RESOURCES);
    var stored = dbRead(keys), equipped = Object.create(null);
    if (equipmentCount) {
        var loadout = dbParse(dbValue(stored, DB_LOADOUT), null);
        if (!loadout || !Array.isArray(loadout.entries) || !loadout.entries.length ||
            loadout.entries.some(function (entry) { return !entry || !Array.isArray(entry.equipmentIds) || entry.equipmentIds.length !== 8; }))
            return dbFail("PLAYER_DATA_MISSING", "장착 정보를 확인할 수 없습니다.");
        loadout.entries.forEach(function (entry) {
            entry.equipmentIds.forEach(function (id) { if (id) equipped[id] = true; });
        });
    }

    var total = 0, found = 0, writes = {};
    for (var k = 0; k < equipmentPages.length; k++) {
        var key = equipmentPages[k], page = dbParse(dbValue(stored, key), null);
        if (!page || !Array.isArray(page.items))
            return dbFail("EQUIPMENT_NOT_FOUND", "판매 대상의 보유 정보가 변경되었습니다.");
        var remaining = [], wanted = selection[key];
        for (var j = 0; j < page.items.length; j++) {
            var item = page.items[j];
            if (!item || wanted[item.instanceId] === undefined) { remaining.push(item); continue; }
            if (!wanted[item.instanceId])
                return dbFail("CORRUPT_PLAYER_DATA", "판매 대상의 장비 ID가 중복되어 있습니다.");
            wanted[item.instanceId] = false;
            if (item.locked || equipped[item.instanceId])
                return dbFail("EQUIPMENT_PROTECTED", "잠겼거나 장착 중인 장비는 판매할 수 없습니다.");
            var prices = dbSalePrice(item.grade);
            var level = Number(item.enhancementLevel);
            if (!prices || (typeof item.enhancementLevel !== "number" && typeof item.enhancementLevel !== "string") ||
                item.enhancementLevel === "" || !dbSafeInteger(level) || level < 0)
                return dbFail("SALE_PRICE_UNAVAILABLE", "장비 등급 또는 강화 단계에 해당하는 판매가를 확인할 수 없습니다.");
            total += prices[0] + prices[1] * level;
            found++;
        }
        if (commit) {
            page.items = remaining;
            writes[key] = JSON.stringify(page);
        }
    }
    if (found !== equipmentCount)
        return dbFail("EQUIPMENT_NOT_FOUND", "판매 대상의 보유 정보가 변경되었습니다.");
    if (resourceSelection.length) {
        var resources = dbParse(dbValue(stored, DB_RESOURCES), null);
        var resourceSale = dbResourceSale(resources, resourceSelection);
        if (!resourceSale.ok) return resourceSale;
        total += resourceSale.total;
        if (commit) writes[DB_RESOURCES] = JSON.stringify(resources);
    }
    if (!dbSafeInteger(total) || total > MAX_CURRENCY - dbGetCurrency("GD"))
        return dbFail("CURRENCY_OUT_OF_RANGE", "판매하면 보유 골드 한도를 초과합니다.");
    if (!commit) return { ok: true, saleGold: total };
    if (args.expectedGold !== total)
        return dbFail("SALE_QUOTE_CHANGED", "판매 가격이 변경되었습니다. 새 가격을 확인해 주세요.");
    return dbExecute(args.requestId, writes, "GD", total,
        { ok: true, code: resourceSelection.length ? "ITEMS_SOLD" : "EQUIPMENT_SOLD", saleGold: total });
}

// Keep the existing command names for clients with equipment sale requests in flight.
handlers.DB_PreviewEquipmentSale = function (args) {
    return dbCall(function () { return dbInventorySale(args || {}, false); });
};

handlers.DB_SellEquipment = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        var transaction = dbReadTransaction(), previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId === args.requestId) return dbResume(transaction);
            return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
        }
        return dbInventorySale(args, true);
    });
};

handlers.DB_SetEquipmentLocked = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        if (typeof args.pageKey !== "string" || !/^DB_Equipment_[0-9]{3}$/.test(args.pageKey) ||
            typeof args.instanceId !== "string" || args.instanceId.length < 8 ||
            typeof args.locked !== "boolean")
            return dbFail("INVALID_EQUIPMENT", "Equipment reference or lock state is invalid.");
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId)
                return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
            return dbResume(transaction);
        }
        var equipment = dbParse(dbValue(dbRead([args.pageKey]), args.pageKey), null);
        if (!equipment || !equipment.items)
            return dbFail("PLAYER_DATA_MISSING", "Equipment page is missing.");
        var item = null;
        for (var i = 0; i < equipment.items.length; i++) {
            if (equipment.items[i] && equipment.items[i].instanceId === args.instanceId) {
                item = equipment.items[i];
                break;
            }
        }
        if (!item) return dbFail("EQUIPMENT_NOT_FOUND", "Equipment is not in the specified page.");
        item.locked = args.locked;
        var writes = {};
        writes[args.pageKey] = JSON.stringify(equipment);
        return dbExecute(args.requestId, writes, null, 0,
            { ok: true, code: "EQUIPMENT_LOCK_UPDATED" });
    });
};

handlers.DB_EnhanceEquipmentChunk = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        if (typeof args.pageKey !== "string" || !/^DB_Equipment_[0-9]{3}$/.test(args.pageKey) ||
            typeof args.instanceId !== "string" || args.instanceId.length < 8)
            return dbFail("INVALID_EQUIPMENT", "Equipment reference is invalid.");
        var maxAttempts = args.maxAttempts === undefined ? 20 : args.maxAttempts;
        if (!dbSafeInteger(maxAttempts) || maxAttempts < 1 || maxAttempts > MAX_BATCH_ATTEMPTS)
            return dbFail("INVALID_ATTEMPTS", "Enhancement attempt count is invalid.");
        var transaction = dbReadTransaction();
        var previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId)
                return dbFail("TRANSACTION_PENDING", "A previous transaction needs recovery.");
            return dbResume(transaction);
        }

        var title = server.GetTitleData({ Keys: [DB_MASTER] });
        var master = dbParse(title.Data && title.Data[DB_MASTER], null);
        if (!master || master.schemaVersion !== 1 || !master.enhancementGold)
            return dbFail("MASTER_DATA_MISSING", "Enhancement costs are not configured.");
        var stored = dbRead([args.pageKey, DB_RESOURCES, DB_PROGRESS]);
        var equipment = dbParse(dbValue(stored, args.pageKey), null);
        var resources = dbParse(dbValue(stored, DB_RESOURCES), null);
        var progress = dbParse(dbValue(stored, DB_PROGRESS), null);
        if (!equipment || !resources || !progress || !equipment.items ||
            !resources.minerals || !progress.pity)
            return dbFail("PLAYER_DATA_MISSING", "Required player data is missing.");
        var item = null;
        for (var i = 0; i < equipment.items.length; i++) {
            if (equipment.items[i].instanceId === args.instanceId) item = equipment.items[i];
        }
        if (item && item.locked) return dbFail("EQUIPMENT_LOCKED", "Equipment is locked.");
        if (!item || !item.options || !item.grade)
            return dbFail("EQUIPMENT_NOT_FOUND", "Equipment is not in the specified page.");
        var gradeIndex = ENHANCE_GRADES.indexOf(item.grade);
        if (gradeIndex < 0 || !dbSafeInteger(Number(item.enhancementLevel)) ||
            Number(item.enhancementLevel) < 0)
            return dbFail("INVALID_EQUIPMENT_STATE", "Equipment state is invalid.");
        var costRule = master.enhancementGold[item.grade];
        if (!costRule || !dbSafeInteger(costRule.base) || !dbSafeInteger(costRule.perLevel) ||
            costRule.base < 0 || costRule.perLevel < 0)
            return dbFail("MASTER_DATA_MISSING", "Enhancement cost for this grade is missing.");
        var minerals = [];
        for (i = 0; i < resources.minerals.length; i++) {
            var stack = resources.minerals[i];
            if (stack && stack.grade === item.grade) {
                if (!dbSafeInteger(stack.quantity) || stack.quantity < 0)
                    return dbFail("MINERAL_MISSING", "Invalid mineral stock.");
                minerals.push(stack);
            }
        }
        if (minerals.length === 0) return dbFail("MINERAL_MISSING", "No mineral stack exists.");
        var pity = null;
        for (i = 0; i < progress.pity.length; i++) {
            if (progress.pity[i].system === "enhance" && progress.pity[i].grade === item.grade)
                pity = progress.pity[i];
        }
        if (!pity) {
            pity = { system: "enhance", grade: item.grade, failures: 0 };
            progress.pity.push(pity);
        }
        if (!dbSafeInteger(pity.failures) || pity.failures < 0 || pity.failures > 100)
            return dbFail("INVALID_PROGRESS", "Enhancement pity is invalid.");

        var balance = dbGetCurrency("GD");
        var spent = 0;
        var attempted = 0;
        var attemptResults = [];
        var succeeded = 0;
        var stoppedBy = "CHUNK_LIMIT";
        for (i = 0; i < maxAttempts; i++) {
            if (dbEnhanceFinished(item, gradeIndex)) { stoppedBy = "MAX_LEVEL"; break; }
            var mineral = null;
            for (var mineralIndex = 0; mineralIndex < minerals.length; mineralIndex++)
                if (minerals[mineralIndex].quantity > 0) { mineral = minerals[mineralIndex]; break; }
            if (!mineral) { stoppedBy = "NO_MINERALS"; break; }
            var level = Number(item.enhancementLevel);
            var cost = costRule.base + level * costRule.perLevel;
            if (!dbSafeInteger(cost) || cost > MAX_CURRENCY)
                return dbFail("COST_OUT_OF_RANGE", "Enhancement cost is out of range.");
            if (spent + cost > balance) { stoppedBy = "NO_GOLD"; break; }
            if (level >= MAX_CURRENCY) { stoppedBy = "MAX_LEVEL"; break; }
            spent += cost;
            mineral.quantity--;
            attempted++;
            var chance = Math.min(100, ENHANCE_BASE_CHANCE[gradeIndex] + pity.failures);
            var success = Math.random() * 100 < chance;
            if (success) {
                succeeded++;
                pity.failures = 0;
                item.enhancementLevel = String(level + 1);
                for (var optionIndex = 0; optionIndex < item.options.length; optionIndex++) {
                    var option = item.options[optionIndex];
                    if (option.value === null || option.value === undefined) continue;
                    var value = Number(option.value);
                    if (!dbSafeInteger(value))
                        return dbFail("INVALID_OPTION", "Equipment option is invalid.");
                    var cap = ENHANCE_OPTION_CAP[gradeIndex];
                    var increased = value + ENHANCE_OPTION_INCREASE[gradeIndex];
                    if (!dbSafeInteger(increased))
                        return dbFail("OPTION_OUT_OF_RANGE", "Equipment option is out of range.");
                    option.value = String(cap === null ? increased : Math.min(cap, increased));
                }
            } else {
                pity.failures = Math.min(100, pity.failures + 1);
            }
            attemptResults.push({ attempt: attempted, succeeded: success, beforeLevel: level,
                afterLevel: Number(item.enhancementLevel), goldSpent: cost, materialSpent: 1 });
        }
        if (dbEnhanceFinished(item, gradeIndex)) stoppedBy = "MAX_LEVEL";
        if (attempted === 0) return dbFail(stoppedBy, "No enhancement attempt was available.");
        var writes = {};
        writes[args.pageKey] = JSON.stringify(equipment);
        writes[DB_RESOURCES] = JSON.stringify(resources);
        writes[DB_PROGRESS] = JSON.stringify(progress);
        var changes = [];
        for (var key in writes) if (writes.hasOwnProperty(key))
            changes.push({ key: key, json: writes[key] });
        return dbExecute(args.requestId, writes, "GD", -spent, {
            ok: true,
            code: "ENHANCEMENT_CHUNK_COMPLETED",
            changes: changes,
            attempted: attempted,
            attemptResults: attemptResults,
            succeeded: succeeded,
            stoppedBy: stoppedBy
        });
    });
};

handlers.DB_EnhanceEquipmentSingle = function (args) {
    args = args || {};
    args.maxAttempts = 1;
    return handlers.DB_EnhanceEquipmentChunk(args);
};

// Growth balance must be supplied explicitly in DB_Master_v1.dragonGrowth.
// No client-provided balance, price, reward or probability is trusted.
function dbGrowthContext(args) {
    if (!args || typeof args.pageKey !== "string" || !/^DB_Dragons_[0-9]{3}$/.test(args.pageKey) ||
        typeof args.instanceId !== "string" || args.instanceId.length < 8)
        return { error: dbFail("INVALID_DRAGON", "Invalid dragon reference.") };
    var masterResult = server.GetTitleData({ Keys: [DB_MASTER] });
    var master = dbParse(masterResult.Data && masterResult.Data[DB_MASTER], null);
    var stored = dbRead([args.pageKey, DB_RESOURCES, DB_LOADOUT, DB_QUEST]);
    var page = dbParse(dbValue(stored, args.pageKey), null);
    var resources = dbParse(dbValue(stored, DB_RESOURCES), null);
    var loadout = dbParse(dbValue(stored, DB_LOADOUT), null);
    var quest = dbParse(dbValue(stored, DB_QUEST), null);
    var questSlots = quest && (quest.slots || quest.dispatchSlots);
    if (!page || !page.items || !resources || !loadout || !loadout.entries || !questSlots)
        return { error: dbFail("PLAYER_DATA_MISSING", "Growth state is missing.") };
    var dragon = null;
    for (var i = 0; i < page.items.length; i++)
        if (page.items[i].instanceId === args.instanceId) dragon = page.items[i];
    if (!dragon) return { error: dbFail("DRAGON_NOT_FOUND", "Dragon is not owned.") };
    for (i = 0; i < loadout.entries.length; i++)
        if ((loadout.entries[i].dragonIds || []).indexOf(args.instanceId) >= 0)
            return { error: dbFail("DRAGON_BUSY", "Dragon is equipped.") };
    for (i = 0; i < questSlots.length; i++)
        if (questSlots[i] === args.instanceId || (questSlots[i] && questSlots[i].dragonId === args.instanceId))
            return { error: dbFail("DRAGON_BUSY", "Dragon is dispatched.") };
    var rule = master && master.schemaVersion === 1 && master.dragonGrowth && master.dragonGrowth[dragon.grade];
    if (!rule || !dbSafeInteger(rule.base) || rule.base < 0 || !dbSafeInteger(rule.perLevel) || rule.perLevel < 0 ||
        !dbSafeInteger(rule.maxLevel) || rule.maxLevel < 1 ||
        ENHANCE_GRADES.indexOf(dragon.grade) < 0 || rule.maxLevel > DRAGON_GROWTH_LEVEL_CAP[ENHANCE_GRADES.indexOf(dragon.grade)] ||
        ["none", "mineral", "egg"].indexOf(rule.materialKind) < 0 ||
        !dbSafeInteger(rule.materialPerAttempt) || rule.materialPerAttempt < 0 || rule.materialPerAttempt > MAX_CURRENCY ||
        (rule.materialKind === "none") !== (rule.materialPerAttempt === 0))
        return { error: dbFail("MASTER_DATA_MISSING", "Dragon growth balance is not configured.") };
    var level = Number(dragon.level), invested = Number(dragon.investedGold || "0");
    if (!dbSafeInteger(level) || level < 1 || level > MAX_CURRENCY || !dbSafeInteger(invested) || invested < 0)
        return { error: dbFail("INVALID_DRAGON_STATE", "Invalid dragon growth state.") };
    var stacks = [], quantity = 0;
    if (rule.materialKind !== "none") {
        var source = resources[rule.materialKind === "mineral" ? "minerals" : "eggs"];
        if (!source || typeof rule.materialGrade !== "string" || typeof rule.materialResourceId !== "string")
            return { error: dbFail("MASTER_DATA_MISSING", "Growth material is not configured.") };
        for (i = 0; i < source.length; i++) {
            var stack = source[i];
            if (!stack || stack.grade !== rule.materialGrade || (stack.resourceId || "") !== rule.materialResourceId) continue;
            if (!dbSafeInteger(stack.quantity) || stack.quantity < 0)
                return { error: dbFail("CORRUPT_PLAYER_DATA", "Invalid growth material stock.") };
            stacks.push(stack); quantity += stack.quantity;
            if (!dbSafeInteger(quantity)) return { error: dbFail("CORRUPT_PLAYER_DATA", "Invalid total material stock.") };
        }
    }
    var balance = dbGetCurrency("GD"), count = 0, spent = 0, stopReason = "CHUNK_LIMIT";
    var cap = rule.maxLevel;
    while (count < MAX_BATCH_ATTEMPTS && level + count < cap) {
        var cost = rule.base + (level + count) * rule.perLevel;
        if (!dbSafeInteger(cost) || cost > MAX_CURRENCY || spent + cost > balance ||
            !dbSafeInteger(invested + spent + cost)) { stopReason = "NO_GOLD"; break; }
        if (rule.materialPerAttempt > 0 && (count + 1) * rule.materialPerAttempt > quantity) { stopReason = "NO_MATERIALS"; break; }
        spent += cost; count++;
    }
    if (level + count >= cap) stopReason = "MAX_LEVEL";
    return { dragon: dragon, page: page, resources: resources, rule: rule, stacks: stacks, invested: invested, stopReason: stopReason,
        plan: { startLevel: level, maxLevel: rule.maxLevel, maxAttempts: count, ruleKey: JSON.stringify(rule),
            goldCost: rule.base + level * rule.perLevel, totalGoldCost: spent,
            materialKind: rule.materialKind, materialGrade: rule.materialGrade || "",
            materialResourceId: rule.materialResourceId || "", materialPerAttempt: rule.materialPerAttempt } };
}

handlers.DB_PreviewDragonGrowth = function (args) {
    return dbCall(function () {
        var context = dbGrowthContext(args);
        return context.error || { ok: true, code: "GROWTH_PREVIEW", growthPlan: context.plan };
    });
};

handlers.DB_GrowDragonBatch = function (args) {
    return dbCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID", "Invalid request ID.");
        if (!dbSafeInteger(args.maxAttempts) || args.maxAttempts < 1 || args.maxAttempts > MAX_BATCH_ATTEMPTS ||
            !dbSafeInteger(args.expectedLevel)) return dbFail("INVALID_ATTEMPTS", "Invalid growth count or level.");
        var transaction = dbReadTransaction(), previous = dbRecent(transaction, args.requestId);
        if (previous) return dbAlreadyApplied(previous);
        if (transaction.pending) {
            if (transaction.pending.requestId !== args.requestId) return dbFail("TRANSACTION_PENDING", "Recovery required.");
            return dbResume(transaction);
        }
        var context = dbGrowthContext(args);
        if (context.error) return context.error;
        var plan = context.plan, rule = context.rule;
        if (args.expectedLevel !== plan.startLevel) return dbFail("GROWTH_CONFLICT", "Dragon level changed.");
        if (args.expectedRuleKey !== plan.ruleKey) return dbFail("GROWTH_CONFLICT", "Growth balance changed; preview again.");
        var count = Math.min(args.maxAttempts, plan.maxAttempts);
        if (count === 0) return dbFail("GROWTH_UNAVAILABLE", "Growth cap reached or insufficient resources.");
        var rows = [], spent = 0;
        for (var i = 0; i < count; i++) {
            var level = plan.startLevel + i, cost = rule.base + level * rule.perLevel;
            spent += cost;
            rows.push({ attempt: i + 1, succeeded: true, beforeLevel: level, afterLevel: level + 1,
                goldSpent: cost, materialSpent: rule.materialPerAttempt });
        }
        var remaining = count * rule.materialPerAttempt;
        for (i = 0; i < context.stacks.length && remaining > 0; i++) {
            var take = Math.min(remaining, context.stacks[i].quantity);
            context.stacks[i].quantity -= take; remaining -= take;
        }
        context.dragon.level = String(plan.startLevel + count);
        context.dragon.investedGold = String(context.invested + spent);
        var writes = {};
        writes[args.pageKey] = JSON.stringify(context.page);
        if (rule.materialPerAttempt > 0) writes[DB_RESOURCES] = JSON.stringify(context.resources);
        return dbExecute(args.requestId, writes, "GD", -spent, { ok: true, code: "DRAGON_GROWN",
            attempted: count, succeeded: count, attemptResults: rows,
            stoppedBy: rule.maxLevel !== -1 && plan.startLevel + count >= rule.maxLevel ? "MAX_LEVEL" :
                count === args.maxAttempts ? "CHUNK_LIMIT" : context.stopReason });
    });
};

// BEGIN GENERATED DEVELOPER INVENTORY CATALOG
var DB_DEVELOPER_CATALOG = {"equipment":{"EQ_HELMET_D":{"type":"Helmet","slot":"Helmet","grade":"D","option":"CRIT_DAMAGE"},"EQ_HELMET_C":{"type":"Helmet","slot":"Helmet","grade":"C","option":"CRIT_DAMAGE"},"EQ_HELMET_B":{"type":"Helmet","slot":"Helmet","grade":"B","option":"CRIT_DAMAGE"},"EQ_HELMET_A":{"type":"Helmet","slot":"Helmet","grade":"A","option":"CRIT_DAMAGE"},"EQ_HELMET_S":{"type":"Helmet","slot":"Helmet","grade":"S","option":"CRIT_DAMAGE"},"EQ_HAT_D":{"type":"Hat","slot":"Helmet","grade":"D","option":"COOLDOWN_HASTE"},"EQ_HAT_C":{"type":"Hat","slot":"Helmet","grade":"C","option":"COOLDOWN_HASTE"},"EQ_HAT_B":{"type":"Hat","slot":"Helmet","grade":"B","option":"COOLDOWN_HASTE"},"EQ_HAT_A":{"type":"Hat","slot":"Helmet","grade":"A","option":"COOLDOWN_HASTE"},"EQ_HAT_S":{"type":"Hat","slot":"Helmet","grade":"S","option":"COOLDOWN_HASTE"},"EQ_ARMOR_D":{"type":"Armor","slot":"Armor","grade":"D","option":"HP_PERCENT"},"EQ_ARMOR_C":{"type":"Armor","slot":"Armor","grade":"C","option":"HP_PERCENT"},"EQ_ARMOR_B":{"type":"Armor","slot":"Armor","grade":"B","option":"HP_PERCENT"},"EQ_ARMOR_A":{"type":"Armor","slot":"Armor","grade":"A","option":"HP_PERCENT"},"EQ_ARMOR_S":{"type":"Armor","slot":"Armor","grade":"S","option":"HP_PERCENT"},"EQ_SWORD_D":{"type":"Sword","slot":"Weapon","grade":"D","option":"ATK_PERCENT"},"EQ_SWORD_C":{"type":"Sword","slot":"Weapon","grade":"C","option":"ATK_PERCENT"},"EQ_SWORD_B":{"type":"Sword","slot":"Weapon","grade":"B","option":"ATK_PERCENT"},"EQ_SWORD_A":{"type":"Sword","slot":"Weapon","grade":"A","option":"ATK_PERCENT"},"EQ_SWORD_S":{"type":"Sword","slot":"Weapon","grade":"S","option":"ATK_PERCENT"},"EQ_BOW_D":{"type":"Bow","slot":"Weapon","grade":"D","option":"RANGE_PERCENT"},"EQ_BOW_C":{"type":"Bow","slot":"Weapon","grade":"C","option":"RANGE_PERCENT"},"EQ_BOW_B":{"type":"Bow","slot":"Weapon","grade":"B","option":"RANGE_PERCENT"},"EQ_BOW_A":{"type":"Bow","slot":"Weapon","grade":"A","option":"RANGE_PERCENT"},"EQ_BOW_S":{"type":"Bow","slot":"Weapon","grade":"S","option":"RANGE_PERCENT"},"EQ_STAFF_D":{"type":"Staff","slot":"Weapon","grade":"D","option":"DRAGON_ATTACK_HASTE"},"EQ_STAFF_C":{"type":"Staff","slot":"Weapon","grade":"C","option":"DRAGON_ATTACK_HASTE"},"EQ_STAFF_B":{"type":"Staff","slot":"Weapon","grade":"B","option":"DRAGON_ATTACK_HASTE"},"EQ_STAFF_A":{"type":"Staff","slot":"Weapon","grade":"A","option":"DRAGON_ATTACK_HASTE"},"EQ_STAFF_S":{"type":"Staff","slot":"Weapon","grade":"S","option":"DRAGON_ATTACK_HASTE"},"EQ_WAND_D":{"type":"Wand","slot":"Weapon","grade":"D","option":"EXTRA_PROJECTILE_CHANCE"},"EQ_WAND_C":{"type":"Wand","slot":"Weapon","grade":"C","option":"EXTRA_PROJECTILE_CHANCE"},"EQ_WAND_B":{"type":"Wand","slot":"Weapon","grade":"B","option":"EXTRA_PROJECTILE_CHANCE"},"EQ_WAND_A":{"type":"Wand","slot":"Weapon","grade":"A","option":"EXTRA_PROJECTILE_CHANCE"},"EQ_WAND_S":{"type":"Wand","slot":"Weapon","grade":"S","option":"EXTRA_PROJECTILE_CHANCE"},"EQ_SHIELD_D":{"type":"Shield","slot":"Offhand","grade":"D","option":"DAMAGE_REFLECT"},"EQ_SHIELD_C":{"type":"Shield","slot":"Offhand","grade":"C","option":"DAMAGE_REFLECT"},"EQ_SHIELD_B":{"type":"Shield","slot":"Offhand","grade":"B","option":"DAMAGE_REFLECT"},"EQ_SHIELD_A":{"type":"Shield","slot":"Offhand","grade":"A","option":"DAMAGE_REFLECT"},"EQ_SHIELD_S":{"type":"Shield","slot":"Offhand","grade":"S","option":"DAMAGE_REFLECT"},"EQ_ARROW_D":{"type":"Arrow","slot":"Offhand","grade":"D","option":"EXTRA_PIERCE_CHANCE"},"EQ_ARROW_C":{"type":"Arrow","slot":"Offhand","grade":"C","option":"EXTRA_PIERCE_CHANCE"},"EQ_ARROW_B":{"type":"Arrow","slot":"Offhand","grade":"B","option":"EXTRA_PIERCE_CHANCE"},"EQ_ARROW_A":{"type":"Arrow","slot":"Offhand","grade":"A","option":"EXTRA_PIERCE_CHANCE"},"EQ_ARROW_S":{"type":"Arrow","slot":"Offhand","grade":"S","option":"EXTRA_PIERCE_CHANCE"},"EQ_BOOK_D":{"type":"MagicBook","slot":"Offhand","grade":"D","option":"HP_SHIELD_PERCENT"},"EQ_BOOK_C":{"type":"MagicBook","slot":"Offhand","grade":"C","option":"HP_SHIELD_PERCENT"},"EQ_BOOK_B":{"type":"MagicBook","slot":"Offhand","grade":"B","option":"HP_SHIELD_PERCENT"},"EQ_BOOK_A":{"type":"MagicBook","slot":"Offhand","grade":"A","option":"HP_SHIELD_PERCENT"},"EQ_BOOK_S":{"type":"MagicBook","slot":"Offhand","grade":"S","option":"HP_SHIELD_PERCENT"},"EQ_ORB_D":{"type":"MagicOrb","slot":"Offhand","grade":"D","option":"PROJECTILE_SIZE"},"EQ_ORB_C":{"type":"MagicOrb","slot":"Offhand","grade":"C","option":"PROJECTILE_SIZE"},"EQ_ORB_B":{"type":"MagicOrb","slot":"Offhand","grade":"B","option":"PROJECTILE_SIZE"},"EQ_ORB_A":{"type":"MagicOrb","slot":"Offhand","grade":"A","option":"PROJECTILE_SIZE"},"EQ_ORB_S":{"type":"MagicOrb","slot":"Offhand","grade":"S","option":"PROJECTILE_SIZE"},"EQ_GLOVES_D":{"type":"Gloves","slot":"Gloves","grade":"D","option":"ATTACK_HASTE"},"EQ_GLOVES_C":{"type":"Gloves","slot":"Gloves","grade":"C","option":"ATTACK_HASTE"},"EQ_GLOVES_B":{"type":"Gloves","slot":"Gloves","grade":"B","option":"ATTACK_HASTE"},"EQ_GLOVES_A":{"type":"Gloves","slot":"Gloves","grade":"A","option":"ATTACK_HASTE"},"EQ_GLOVES_S":{"type":"Gloves","slot":"Gloves","grade":"S","option":"ATTACK_HASTE"},"EQ_BOOTS_D":{"type":"Boots","slot":"Boots","grade":"D","option":"MOVE_HASTE"},"EQ_BOOTS_C":{"type":"Boots","slot":"Boots","grade":"C","option":"MOVE_HASTE"},"EQ_BOOTS_B":{"type":"Boots","slot":"Boots","grade":"B","option":"MOVE_HASTE"},"EQ_BOOTS_A":{"type":"Boots","slot":"Boots","grade":"A","option":"MOVE_HASTE"},"EQ_BOOTS_S":{"type":"Boots","slot":"Boots","grade":"S","option":"MOVE_HASTE"},"EQ_NECKLACE_D":{"type":"Necklace","slot":"Necklace","grade":"D","option":"CRIT_CHANCE_HASTE"},"EQ_NECKLACE_C":{"type":"Necklace","slot":"Necklace","grade":"C","option":"CRIT_CHANCE_HASTE"},"EQ_NECKLACE_B":{"type":"Necklace","slot":"Necklace","grade":"B","option":"CRIT_CHANCE_HASTE"},"EQ_NECKLACE_A":{"type":"Necklace","slot":"Necklace","grade":"A","option":"CRIT_CHANCE_HASTE"},"EQ_NECKLACE_S":{"type":"Necklace","slot":"Necklace","grade":"S","option":"CRIT_CHANCE_HASTE"},"EQ_RING_D":{"type":"Ring","slot":"Ring","grade":"D","option":"DODGE_CHANCE_HASTE"},"EQ_RING_C":{"type":"Ring","slot":"Ring","grade":"C","option":"DODGE_CHANCE_HASTE"},"EQ_RING_B":{"type":"Ring","slot":"Ring","grade":"B","option":"DODGE_CHANCE_HASTE"},"EQ_RING_A":{"type":"Ring","slot":"Ring","grade":"A","option":"DODGE_CHANCE_HASTE"},"EQ_RING_S":{"type":"Ring","slot":"Ring","grade":"S","option":"DODGE_CHANCE_HASTE"}},"dragons":{"fire":"FIRE_BASIC","ice":"ICE_BASIC","thunder":"LIGHTNING_BASIC","gold":"GOLD_BASIC","wind":"WIND_BASIC","water":"WATER_BASIC","earth":"EARTH_BASIC","dark":"DARK_BASIC","silver":"SILVER_BASIC","fog":"FOG_BASIC","time":"TIME_BASIC"},"options":["HP_PERCENT","CRIT_DAMAGE","COOLDOWN_HASTE","ATK_PERCENT","RANGE_PERCENT","DRAGON_ATTACK_HASTE","EXTRA_PROJECTILE_CHANCE","DAMAGE_REFLECT","EXTRA_PIERCE_CHANCE","HP_SHIELD_PERCENT","PROJECTILE_SIZE","ATTACK_HASTE","MOVE_HASTE","CRIT_CHANCE_HASTE","DODGE_CHANCE_HASTE"],"fragments":{"book_cooldown":"D","book_critical":"D","book_atk_up":"D","book_aspd_up":"D","book_hp_up":"D","book_move_up":"D","book_enchant_fire":"C","book_enchant_ice":"C","book_enchant_crun":"C","book_volcano":"B","book_lightning":"B","book_icewall":"B","book_protection":"B","book_assist":"B","book_magnet":"A","book_guardian":"A","book_firework":"A","book_hammer":"A","book_berserker":"S","book_homerun":"S"},"characterTraining":{"baseAttack":100,"baseHp":1000,"percentPerLevel":1,"costGrade":"D","growthBaseGold":20,"costFormula":"quadratic-5-0.5-v1"}};
var DB_EQUIPMENT_SELL_PRICES = {"D":[20,2],"C":[80,8],"B":[180,18],"A":[320,32],"S":[500,50]};
// END GENERATED DEVELOPER INVENTORY CATALOG
