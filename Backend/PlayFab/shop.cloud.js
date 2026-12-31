// Included after dragonbreeder.cloud.js and the generated DB_SHOP_TABLE.
// Classic CloudScript journal: recover partial API writes; it is not a distributed lock.
var DB_SHOP = "DB_Shop_v1";
var dbShopRequestContext = null;
function dbShopCall(fn) {
    // Classic CloudScript may reuse its JS environment. Never retain a player's
    // data or title configuration beyond this invocation, including on failure.
    var previous = dbShopRequestContext;
    dbShopRequestContext = {};
    try { return dbCall(fn); }
    finally { dbShopRequestContext = previous; }
}
function dbShopRead() {
    var context = dbShopRequestContext;
    if (context && context.readOnly) return context.readOnly;
    var data = dbRead([DB_SHOP, "DB_ShopAccount_v1", DB_PROFILE]);
    if (context) context.readOnly = data;
    return data;
}
function dbShopCurrency(code) {
    var context = dbShopRequestContext;
    var inventory = context && context.inventory;
    if (!inventory) {
        inventory = server.GetUserInventory({ PlayFabId: currentPlayerId });
        if (context) context.inventory = inventory;
    }
    var value = inventory.VirtualCurrency && inventory.VirtualCurrency[code];
    return value === undefined || value === null ? 0 : value;
}
function dbShopTransaction() {
    var context = dbShopRequestContext;
    if (context && context.journal) return context.journal;
    var journal = dbReadTransaction();
    if (context) context.journal = journal;
    return journal;
}
function dbShopDocument() {
    var value = dbValue(dbShopRead(), DB_SHOP);
    var data = value ? JSON.parse(value) : { schemaVersion: 1, revision: 0, pendingResult: null };
    if (data.schemaVersion !== 1 || !dbSafeInteger(data.revision) || data.revision < 0)
        throw new Error("CORRUPT_PLAYER_DATA");
    return data;
}
function dbShopEnabled() {
    return dbShopConfig().enabled === true;
}
function dbShopConfig() {
    if (dbShopRequestContext && dbShopRequestContext.config) return dbShopRequestContext.config;
    var data = server.GetTitleData({ Keys: ["DB_ShopRuntime_v1"] }).Data || {};
    var config = data.DB_ShopRuntime_v1 ? JSON.parse(data.DB_ShopRuntime_v1) : {};
    if (dbShopRequestContext) dbShopRequestContext.config = config;
    return config;
}
function dbShopDay() { return Math.floor((Date.now() + 9 * 3600000) / 86400000); }
function dbShopAccount() {
    var raw = dbValue(dbShopRead(), "DB_ShopAccount_v1");
    var doc = raw ? JSON.parse(raw) : { schemaVersion: 1, purchases: {}, daily: {}, tickets: 0, passes: [], adFree: false };
    if (doc.schemaVersion !== 1 || !doc.purchases || !doc.daily || !Array.isArray(doc.passes) || !dbSafeInteger(doc.tickets) || doc.tickets < 0)
        throw new Error("INVALID_SHOP_ACCOUNT");
    return doc;
}
function dbShopClaimable(account, day) {
    return account.passes.reduce(function (sum, pass) {
        var unlocked = Math.max(0, Math.min(pass.days, day - pass.startDay + 1));
        return sum + Math.max(0, unlocked - pass.claimedDays) * pass.dailyRuby;
    }, 0);
}
function dbShopChestReady() {
    var c = typeof DB_SHOP_REWARD_RULES === "undefined" ? null : DB_SHOP_REWARD_RULES;
    return !!c && ["D", "C", "B", "A", "S"].every(function (g) {
        return c.initialOptionByGrade && dbSafeInteger(c.initialOptionByGrade[g]) && c.initialOptionByGrade[g] > 0 &&
            c.initialOptionByGrade[g] <= (g === "S" ? MAX_CURRENCY : ({ D:20, C:40, B:60, A:100 })[g]) &&
            Object.keys(DB_DEVELOPER_CATALOG.fragments).some(function (id) { return DB_DEVELOPER_CATALOG.fragments[id] === g; });
    });
}
function dbShopProduct(id) {
    for (var i = 0; i < DB_SHOP_TABLE.products.length; i++)
        if (DB_SHOP_TABLE.products[i].id === id) return DB_SHOP_TABLE.products[i];
    return null;
}
function dbShopSupported(p) {
    if (!p) return false;
    if (p.rewardType === 0 && !dbShopChestReady()) return false;
    if (p.priceCurrency === 2) return dbShopConfig().googlePlayVerifiedPurchases === true;
    if (p.priceCurrency === 3) return dbShopAccount().adFree || dbShopConfig().adMobVerifiedRewards === true;
    return p.priceCurrency === 0 || p.priceCurrency === 1;
}
function dbShopState(version) {
    var doc = dbShopDocument(), gold = dbShopCurrency("GD"), ruby = dbShopCurrency("RB");
    var enabled = DB_SHOP_TABLE.valid === true && dbShopEnabled();
    var match = version === DB_SHOP_TABLE.version, account = dbShopAccount(), day = dbShopDay();
    return { ready: enabled && match, catalogVersion: DB_SHOP_TABLE.version,
        notice: !match ? "상품 정보가 변경되었습니다. 앱을 업데이트해 주세요." :
            !enabled ? "상점 운영 설정이 준비되지 않았습니다." : "",
        revision: DB_SHOP_TABLE.version + ":" + doc.revision + ":" + gold + ":" + ruby + ":" + day,
        needsRecovery: !!dbShopTransaction().pending,
        pendingResult: doc.pendingResult,
        products: DB_SHOP_TABLE.products.map(function (p) {
            var count = account.purchases[p.id] || 0, daily = account.daily[p.id], used = daily && daily.day === day ? daily.count : 0;
            var claim = p.id === "ruby_pass" ? dbShopClaimable(account, day) : 0;
            var ticket = p.id === "chest_eleven" && account.tickets > 0;
            var supported = claim > 0 || ticket && dbShopChestReady() || dbShopSupported(p);
            var active = p.id === "ruby_pass" && account.passes.some(function (pass) { return day < pass.startDay + pass.days; });
            var remaining = p.dailyLimit < 0 ? -1 : Math.max(0, p.dailyLimit - used);
            var allowed = claim > 0 || (!active && (p.accountPurchaseLimit < 0 || count < p.accountPurchaseLimit) && remaining !== 0);
            return { productId: p.id, available: enabled && match && supported && allowed,
                hasPrice: supported, price: claim > 0 || ticket ? 0 : p.referencePrice, localizedPrice: p.referenceCashPrice,
                remainingDaily: remaining, dailyLimit: p.dailyLimit, purchased: count > 0,
                firstPurchase: count === 0 && p.firstPurchaseMultiplier > 1, activePass: active, adFree: account.adFree,
                claimableRuby: claim, useTicket: ticket, ticketCount: account.tickets,
                notice: claim > 0 ? "수령 가능 루비 " + claim : supported ? "" : p.rewardType === 0 ? "상자 지급 설정 준비 중" :
                    p.priceCurrency === 3 ? "AdMob 연결 준비 중" : "Google Play 결제 연결 준비 중" };
        }) };
}
function dbShopReply(result, version) {
    // Writes may have changed documents and currency since quote validation.
    // Mutation/reconciliation itself always uses the uncached core functions.
    if (dbShopRequestContext) {
        dbShopRequestContext.readOnly = null;
        dbShopRequestContext.inventory = null;
    }
    result.shopState = dbShopState(version);
    if (result.balances) result.balances = [
        { code: "GD", value: dbShopCurrency("GD") }, { code: "RB", value: dbShopCurrency("RB") }
    ];
    return result;
}
function dbShopReceipt(id) {
    if (!dbCheckRequestId(id)) throw new Error("INVALID_REQUEST_ID");
    var key = "DB_ShopReceipt_" + id;
    var raw = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [key] }).Data || {};
    return raw[key] ? JSON.parse(raw[key].Value) : null;
}
function dbShopQuote(args) {
    var state = dbShopState(args.catalogVersion), p = dbShopProduct(args.productId);
    var ps = state.products.filter(function (s) { return s.productId === args.productId; })[0];
    var can = state.ready && !state.needsRecovery && !state.pendingResult && ps && ps.available;
    return { canExecute: !!can, quoteId: state.revision + ":" + args.productId,
        revision: state.revision, currency: ps && (ps.claimableRuby > 0 || ps.useTicket) ? 0 : p ? p.priceCurrency : 0,
        price: ps ? ps.price : 0, localizedPrice: ps ? ps.localizedPrice : "",
        details: ps && ps.claimableRuby > 0 ? "해금된 루비 " + ps.claimableRuby + "개 수령" : ps && ps.useTicket ? "11회 이용권 1장 사용" : p ? p.description : "상품을 찾을 수 없습니다." };
}

function dbShopProof(args, p, account) {
    if (p.priceCurrency < 2 || p.priceCurrency === 3 && account.adFree) return null;
    // Only a trusted Google Play / AdMob verifier may create these InternalData records.
    // A client receipt, SDK completion flag or arbitrary proofId is never authority.
    if (!dbCheckRequestId(args.proofId)) throw new Error("SHOP_VERIFICATION_REQUIRED");
    var key = "DB_ShopProof_" + args.proofId;
    var row = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [key] }).Data || {};
    var proof = row[key] ? JSON.parse(row[key].Value) : null;
    if (!proof || proof.schemaVersion !== 1 || proof.playerId !== currentPlayerId || proof.requestId !== args.requestId || proof.productId !== p.id ||
        proof.kind !== (p.priceCurrency === 2 ? "google_play" : "admob") || !dbSafeInteger(proof.expiresAtUtcMs) ||
        proof.expiresAtUtcMs <= Date.now() || proof.consumedBy && proof.consumedBy !== args.requestId)
        throw new Error("SHOP_VERIFICATION_REQUIRED");
    proof.consumedBy = args.requestId;
    return { key: key, json: JSON.stringify(proof) };
}

function dbShopDraw(p, requestId, writes) {
    if (!dbShopChestReady()) throw new Error("SHOP_CHEST_NOT_READY");
    var grades = [], types = [], ranks = ["D", "C", "B", "A", "S"], minimum = ranks.indexOf(p.guaranteedMinGrade), count = 0;
    for (var i = 0; i < p.drawCount; i++) {
        var r = Math.random(), t = Math.random();
        grades.push(r < .5 ? "D" : r < .83 ? "C" : r < .97 ? "B" : r < .998 ? "A" : "S");
        types.push(t < .3 ? "equipment" : t < .55 ? "egg" : t < .8 ? "mineral" : "fragment");
        if (ranks.indexOf(grades[i]) >= minimum) count++;
    }
    for (i = grades.length - 1; count < p.guaranteedMinCount && i >= 0; i--)
        if (ranks.indexOf(grades[i]) < minimum) { grades[i] = p.guaranteedMinGrade; count++; }
    var stored = server.GetUserReadOnlyData({ PlayFabId: currentPlayerId });
    var pages = dbDeveloperPages(stored, "DB_Equipment_");
    var resources = dbParse(dbValue(stored, DB_RESOURCES), { schemaVersion: 1, eggs: [], minerals: [], scrollFragments: [] });
    if (resources.schemaVersion !== 1) throw new Error("INVALID_RESOURCE_STATE");
    var rewards = [], rules = DB_SHOP_REWARD_RULES;
    for (i = 0; i < grades.length; i++) {
        var grade = grades[i], type = types[i], quantity = type === "mineral" ? rules.mineralQuantity : type === "fragment" ? rules.scrollFragmentQuantity : 1;
        var id = "", name = "";
        if (type === "equipment") {
            var candidates = Object.keys(DB_DEVELOPER_CATALOG.equipment).filter(function (k) { return DB_DEVELOPER_CATALOG.equipment[k].grade === grade; });
            var slots = candidates.map(function (key) { return DB_DEVELOPER_CATALOG.equipment[key].slot; }).filter(function (slot, n, all) { return all.indexOf(slot) === n; });
            var slot = slots[Math.floor(Math.random() * slots.length)];
            candidates = candidates.filter(function (key) { return DB_DEVELOPER_CATALOG.equipment[key].slot === slot; });
            id = candidates[Math.floor(Math.random() * candidates.length)];
            var definition = DB_DEVELOPER_CATALOG.equipment[id];
            dbDeveloperAppend(pages, { instanceId: "shop_eq_" + requestId + "_" + i, itemType: definition.type,
                equipmentSlot: definition.slot, grade: grade, enhancementLevel: "0", locked: false,
                options: [{ id: definition.option, value: String(rules.initialOptionByGrade[grade]) }] }, writes);
            name = rules.equipmentNames && rules.equipmentNames[id] || definition.type;
        } else {
            var field = type === "egg" ? "eggs" : type === "mineral" ? "minerals" : "scrollFragments";
            if (!resources[field]) resources[field] = [];
            if (!Array.isArray(resources[field])) throw new Error("INVALID_RESOURCE_STATE");
            if (type === "fragment") {
                candidates = Object.keys(DB_DEVELOPER_CATALOG.fragments).filter(function (k) { return DB_DEVELOPER_CATALOG.fragments[k] === grade; });
                id = candidates[Math.floor(Math.random() * candidates.length)];
            }
            var stack = resources[field].filter(function (s) { return s.grade === grade && (s.resourceId || "") === id; })[0];
            if (!stack) { stack = { grade: grade, resourceId: id, quantity: 0 }; resources[field].push(stack); }
            var owned = resources[field].reduce(function (sum, s) {
                if (!s || !dbSafeInteger(s.quantity) || s.quantity < 0) throw new Error("INVALID_RESOURCE_STATE");
                return sum + (s.grade === grade && (s.resourceId || "") === id ? s.quantity : 0);
            }, 0);
            if (!dbSafeInteger(owned) || owned + quantity > MAX_CURRENCY) throw new Error("RESOURCE_QUANTITY_OUT_OF_RANGE");
            stack.quantity += quantity;
            name = type === "egg" ? "순정 알" : type === "mineral" ? "광석" : id + " 스크롤 조각";
        }
        rewards.push({ name: name, grade: grade, quantity: quantity, itemId: id, rewardType: type, details: "인벤토리에 반영되었습니다." });
    }
    var eggCount = (resources.eggs || []).reduce(function (sum, s) {
        if (!s || !dbSafeInteger(s.quantity) || s.quantity < 0) throw new Error("INVALID_RESOURCE_STATE");
        return sum + s.quantity;
    }, 0);
    if (pages.count + eggCount > 500) throw new Error("INVENTORY_CAPACITY_EXCEEDED");
    writes[DB_RESOURCES] = JSON.stringify(resources);
    Object.keys(writes).forEach(function (key) { if (dbUtf8Bytes(writes[key]) > 8192) throw new Error("INVENTORY_DOCUMENT_TOO_LARGE"); });
    return rewards;
}
handlers.DB_ShopState = function (args) {
    return dbShopCall(function () { return dbShopReply({ ok: true }, (args || {}).catalogVersion); });
};
handlers.DB_ShopPreview = function (args) {
    return dbShopCall(function () { args = args || {}; return dbShopReply({ ok: true, shopQuote: dbShopQuote(args) }, args.catalogVersion); });
};
handlers.DB_ShopPurchase = function (args) {
    return dbShopCall(function () {
        args = args || {};
        if (!dbCheckRequestId(args.requestId)) return dbFail("INVALID_REQUEST_ID");
        var signature = JSON.stringify(args.proofId ? [args.productId, args.quoteId, args.catalogVersion, args.proofId] : [args.productId, args.quoteId, args.catalogVersion]);
        var receipt = dbShopReceipt(args.requestId), journal = dbShopTransaction();
        if (receipt) {
            if (receipt.signature !== signature) return dbFail("REQUEST_ID_CONFLICT");
            if (journal.pending) {
                if (journal.pending.requestId !== args.requestId) return dbFail("TRANSACTION_PENDING");
                dbResume(journal);
            }
            return dbShopReply({ ok: true, shopResult: receipt.acknowledged ? null : receipt.result,
                balances: [{ code: "GD", value: dbShopCurrency("GD") }, { code: "RB", value: dbShopCurrency("RB") }] }, args.catalogVersion);
        }
        if (journal.pending) {
            if (journal.pending.requestId !== args.requestId) return dbFail("TRANSACTION_PENDING");
            if (!journal.pending.shopReceipt || journal.pending.shopReceipt.signature !== signature) return dbFail("REQUEST_ID_CONFLICT");
            return dbShopReply(dbResume(journal), args.catalogVersion);
        }
        if (dbRecent(journal, args.requestId)) return dbFail("REQUEST_ID_CONFLICT");
        var quote = dbShopQuote(args), p = dbShopProduct(args.productId);
        if (!quote.canExecute) return dbFail("SHOP_UNAVAILABLE", "현재 구매할 수 없는 상품입니다.");
        if (args.quoteId !== quote.quoteId) return dbFail("SHOP_QUOTE_EXPIRED", "상품 정보가 변경되었습니다. 다시 선택해 주세요.");
        if (!dbValue(dbShopRead(), DB_PROFILE)) return dbFail("PROFILE_REQUIRED");
        var account = dbShopAccount(), day = dbShopDay();
        var claim = p.id === "ruby_pass" ? dbShopClaimable(account, day) : 0;
        var useTicket = p.id === "chest_eleven" && account.tickets > 0;
        var currency = claim > 0 || useTicket || p.priceCurrency >= 2 ? null : p.priceCurrency === 0 ? "GD" : "RB";
        if (currency && dbShopCurrency(currency) < p.referencePrice) return dbFail("INSUFFICIENT_CURRENCY", "재화가 부족합니다.");
        var proof = claim > 0 || useTicket ? null : dbShopProof(args, p, account);
        var bought = account.purchases[p.id] || 0;
        var multiplier = bought === 0 ? p.firstPurchaseMultiplier : 1;
        var gold = claim > 0 ? 0 : p.rewardGold * multiplier, ruby = claim > 0 ? claim : p.rewardRuby * multiplier, rank = 0;
        if (claim > 0) {
            account.passes.forEach(function (pass) { pass.claimedDays = Math.max(pass.claimedDays, Math.max(0, Math.min(pass.days, day - pass.startDay + 1))); });
        } else {
            if (useTicket) account.tickets--;
            if (account.tickets + p.chestElevenTicketCount > MAX_CURRENCY) return dbFail("RESOURCE_QUANTITY_OUT_OF_RANGE");
            account.tickets += p.chestElevenTicketCount;
            account.purchases[p.id] = bought + 1;
            if (p.dailyLimit >= 0) {
                var daily = account.daily[p.id];
                account.daily[p.id] = { day: day, count: (daily && daily.day === day ? daily.count : 0) + 1 };
            }
            if (p.rewardType === 4) account.passes.push({ startDay: day, days: p.durationDays, dailyRuby: p.dailyRuby, claimedDays: 0 });
            if (p.rewardType === 5) account.adFree = true;
        }
        if (p.rewardType === 1) {
            var roll = Math.random() * 100;
            rank = roll < 1 ? 1 : roll < 6 ? 2 : roll < 36 ? 3 : 4;
            gold = p.lotteryGold[rank - 1];
        }
        if (!dbSafeInteger(gold) || gold < 0 || !dbSafeInteger(ruby) || ruby < 0) throw new Error("INVALID_SHOP_TABLE");
        var deltas = { GD: gold, RB: ruby };
        if (currency) deltas[currency] -= p.referencePrice;
        var steps = [];
        ["RB", "GD"].forEach(function (code) {
            var before = dbShopCurrency(code), after = before + deltas[code];
            if (!dbSafeInteger(after) || after < 0 || after > MAX_CURRENCY) throw new Error("CURRENCY_OUT_OF_RANGE");
            if (deltas[code]) steps.push({ currency: code, delta: deltas[code], preBalance: before, nextBalance: after });
        });
        var result = { success: true, transactionId: args.requestId, productId: p.id,
            kind: p.rewardType === 1 ? 2 : p.rewardType === 0 ? 1 : 0, lotteryRank: rank, lotteryGold: rank ? gold : 0,
            canInstantReveal: false, message: "구매가 완료되었습니다.", rewards: [] };
        if (gold > 0) result.rewards.push({ name: "골드", quantity: gold, grade: "" });
        if (ruby > 0) result.rewards.push({ name: "루비", quantity: ruby, grade: "" });
        var writes = {};
        if (p.rewardType === 0) result.rewards = dbShopDraw(p, args.requestId, writes);
        if (p.chestElevenTicketCount > 0 && claim === 0) result.rewards.push({ name: "11회 이용권", quantity: p.chestElevenTicketCount });
        var doc = dbShopDocument(); doc.revision++; doc.pendingResult = result;
        writes[DB_SHOP] = JSON.stringify(doc);
        account.passes = account.passes.filter(function (pass) { return pass.claimedDays < pass.days || day < pass.startDay + pass.days; });
        writes.DB_ShopAccount_v1 = JSON.stringify(account);
        Object.keys(writes).forEach(function (key) { if (dbUtf8Bytes(writes[key]) > 8192) throw new Error("INVENTORY_DOCUMENT_TOO_LARGE"); });
        journal.pending = { requestId: args.requestId, phase: "prepared", currencies: steps,
            writes: writes, response: { ok: true, code: "SHOP_PURCHASED", shopResult: result },
            shopReceipt: { key: "DB_ShopReceipt_" + args.requestId, signature: signature }, shopProof: proof };
        dbWriteTransaction(journal);
        return dbShopReply(dbResume(journal), args.catalogVersion);
    });
};
handlers.DB_ShopRecover = function (args) {
    return dbShopCall(function () {
        args = args || {};
        var journal = dbShopTransaction();
        var resumed = !!journal.pending;
        if (journal.pending) dbResume(journal);
        var receipt = args.requestId ? dbShopReceipt(args.requestId) : null;
        return dbShopReply({ ok: true, reloadRequired: resumed, shopResult: receipt ? receipt.acknowledged ? null : receipt.result : dbShopDocument().pendingResult,
            shopRequestFound: !!receipt, balances: [{ code: "GD", value: dbShopCurrency("GD") }, { code: "RB", value: dbShopCurrency("RB") }] }, args.catalogVersion);
    });
};
handlers.DB_ShopAcknowledge = function (args) {
    return dbShopCall(function () {
        args = args || {};
        var receipt = dbShopReceipt(args.transactionId);
        if (!receipt) return dbFail("SHOP_RECEIPT_NOT_FOUND");
        var journal = dbShopTransaction(), requestId = "ack_" + args.transactionId;
        if (journal.pending) {
            if (journal.pending.requestId !== requestId) return dbFail("TRANSACTION_PENDING");
            return dbShopReply(dbResume(journal), args.catalogVersion);
        }
        if (receipt.acknowledged) return dbShopReply({ ok: true }, args.catalogVersion);
        var doc = dbShopDocument();
        if (!doc.pendingResult || doc.pendingResult.transactionId !== args.transactionId) return dbFail("SHOP_RECEIPT_CONFLICT");
        receipt.acknowledged = true; doc.pendingResult = null; doc.revision++;
        var writes = {}; writes[DB_SHOP] = JSON.stringify(doc);
        journal.pending = { requestId: requestId, phase: "prepared", writes: writes,
            response: { ok: true, code: "SHOP_ACKNOWLEDGED" },
            shopAcknowledge: { key: "DB_ShopReceipt_" + args.transactionId, json: JSON.stringify(receipt) } };
        dbWriteTransaction(journal);
        return dbShopReply(dbResume(journal), args.catalogVersion);
    });
};
