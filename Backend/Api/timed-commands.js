// Loaded alongside the shared game rules by the PostgreSQL runtime.
const timedNestKey = 'DB_Nest_v1';
const timedUnlockCosts = [0, 3000, 10000, 30000, 100000, 300000];
const dispatchMaxSeconds = 12 * 60 * 60;

function timedNow() { return Math.floor(Date.now() / 1000); }

function timedNest(stored) {
    const state = dbParse(dbValue(stored, timedNestKey), { schemaVersion: 1, jobs: [], unlockedHatchSlots: 1 });
    state.unlockedHatchSlots = Math.max(1, state.unlockedHatchSlots ?? 1);
    if (state.schemaVersion !== 1 || !Number.isInteger(state.unlockedHatchSlots) || state.unlockedHatchSlots > timedUnlockCosts.length ||
        !Array.isArray(state.jobs) || state.jobs.some(job => !job?.id || !job.reward)) throw new Error('INVALID_NEST_STATE');
    const hatchSlots = state.jobs.filter(job => job.kind === 'Hatching').map(job => job.slot ?? 0);
    if (hatchSlots.some(slot => !Number.isInteger(slot) || slot < 0 || slot >= state.unlockedHatchSlots) ||
        new Set(hatchSlots).size !== hatchSlots.length) throw new Error('INVALID_NEST_STATE');
    return state;
}

handlers.DB_StartHatching = args => dbCall(() => {
    const stored = dbRead([timedNestKey, DB_RESOURCES]);
    const nest = timedNest(stored);
    const { slot, grade, requestId } = args;
    if (!dbCheckRequestId(requestId) || !Number.isInteger(slot) || typeof grade !== 'string' || !ENHANCE_GRADES.includes(grade)) return dbFail('INVALID_HATCH_REQUEST');
    if (slot < 0 || slot >= nest.unlockedHatchSlots || nest.jobs.some(job => job.kind === 'Hatching' && (job.slot ?? 0) === slot)) return dbFail('HATCH_SLOT_UNAVAILABLE');
    const resources = dbParse(dbValue(stored, DB_RESOURCES), null);
    const egg = resources?.eggs?.find(stack => stack?.grade === grade && Number.isSafeInteger(stack.quantity) && stack.quantity > 0);
    if (!egg) return dbFail('EGG_NOT_OWNED');
    const cost = DB_NEST_HATCH_GOLD[grade];
    if (dbGetCurrency('GD') < cost) return dbFail('NOT_ENOUGH_GOLD');
    egg.quantity--;
    // The public job contains an egg grade for the existing slot view. Roll the species only when claiming.
    nest.jobs.push({ id: requestId, slot, kind: 'Hatching', completedAtUtc: timedNow() + DB_NEST_HATCH_SECONDS[grade], succeeded: true, reward: { grade } });
    return dbExecute(requestId, { [timedNestKey]: JSON.stringify(nest), [DB_RESOURCES]: JSON.stringify(resources) }, 'GD', -cost,
        { ok: true, code: 'HATCH_STARTED' });
});

handlers.DB_UnlockHatchSlot = args => dbCall(() => {
    const nest = timedNest(dbRead([timedNestKey]));
    if (!Number.isInteger(args.slot) || args.slot !== nest.unlockedHatchSlots || args.slot >= timedUnlockCosts.length) return dbFail('HATCH_SLOT_UNAVAILABLE');
    const cost = timedUnlockCosts[args.slot];
    if (dbGetCurrency('GD') < cost) return dbFail('NOT_ENOUGH_GOLD');
    nest.unlockedHatchSlots++;
    return dbExecute(args.requestId, { [timedNestKey]: JSON.stringify(nest) }, 'GD', -cost, { ok: true, code: 'HATCH_SLOT_UNLOCKED' });
});

handlers.DB_ClaimNestJob = args => dbCall(() => {
    const stored = dbRead(null);
    const nest = timedNest(stored);
    const job = nest.jobs.find(job => job.id === args.jobId);
    if (!job || !['Breeding', 'Hatching'].includes(job.kind)) return dbFail('NEST_JOB_MISSING');
    if (job.kind === 'Hatching' && (!Number.isSafeInteger(job.completedAtUtc) || job.completedAtUtc > timedNow())) return dbFail('NEST_NOT_READY');
    if (!ENHANCE_GRADES.includes(job.reward.grade)) return dbFail('INVALID_NEST_STATE');

    const reward = { ...job.reward };
    if (job.kind === 'Hatching' && !reward.instanceId) {
        const pool = Object.keys(DB_DEVELOPER_CATALOG.dragons);
        const speciesId = pool[serverRandomInt(pool.length)];
        Object.assign(reward, { speciesId, instanceId: `nest-${job.id}`, level: '1', investedGold: '0',
            skillIds: [DB_DEVELOPER_CATALOG.dragons[speciesId]] });
    }
    if (reward.speciesId === 'lightning') reward.speciesId = 'thunder';
    if (!reward.instanceId || !Object.hasOwn(DB_DEVELOPER_CATALOG.dragons, reward.speciesId)) return dbFail('INVALID_NEST_STATE');
    const progress = dbParse(dbValue(stored, DB_PROGRESS), null);
    if (!Array.isArray(progress?.codex)) return dbFail('INVALID_PROGRESS_STATE');
    const discovery = `${reward.speciesId}_baby`;
    if (!progress.codex.includes(discovery)) progress.codex.push(discovery);
    nest.jobs = nest.jobs.filter(other => other.id !== job.id);
    const writes = { [timedNestKey]: JSON.stringify(nest), [DB_PROGRESS]: JSON.stringify(progress) };
    dbDeveloperAppend(dbDeveloperPages(stored, 'DB_Dragons_'), reward, writes);
    return dbExecute(args.requestId, writes, null, 0, { ok: true, code: 'NEST_JOB_CLAIMED', dragonId: reward.instanceId, nestSucceeded: job.succeeded === true });
});

function dispatchHourly(dragon) {
    const level = Number(dragon?.level);
    const multiplier = { D: 2, C: 3, B: 4, A: 6, S: 10 }[dragon?.grade];
    return multiplier && Number.isSafeInteger(level) && level >= 1 && level <= 100
        ? Math.floor(multiplier * (49 + level) / 2) : 0;
}

function dispatchState(stored, now) {
    const quest = dbParse(dbValue(stored, DB_QUEST), { schemaVersion: 1, dispatchSlots: [] });
    if (![1, 2].includes(quest.schemaVersion) || (quest.slots != null && !Array.isArray(quest.slots))) throw new Error('INVALID_QUEST_STATE');
    const dragons = Object.values(dbDeveloperPages(stored, 'DB_Dragons_').values).flatMap(page => page.items);
    const byId = new Map(dragons.map(dragon => [dragon.instanceId, dragon]));
    const elapsed = quest.lastAccrualUtc > 0 ? Math.max(0, now - quest.lastAccrualUtc) : 0;
    quest.slots = timedUnlockCosts.map((unlockCost, index) => {
        const saved = quest.slots?.find(slot => slot?.index === index);
        const dragonId = saved ? saved.dragonId : quest.dispatchSlots?.[index];
        const slot = saved ?? { index, unlocked: index === 0 || !!dragonId, dragonId, productionSeconds: 0, accruedGold: 0, hourlyGold: dispatchHourly(byId.get(dragonId)) };
        slot.unlockCost = unlockCost;
        if (!Number.isSafeInteger(slot.accruedGold) || slot.accruedGold < 0 || !Number.isSafeInteger(slot.hourlyGold) || slot.hourlyGold < 0 ||
            !Number.isFinite(slot.productionSeconds) || slot.productionSeconds < 0 || slot.productionSeconds > dispatchMaxSeconds) throw new Error('INVALID_QUEST_STATE');
        if (slot.unlocked && dragonId) {
            const next = Math.min(dispatchMaxSeconds, slot.productionSeconds + elapsed);
            slot.accruedGold += Math.floor(slot.hourlyGold * next / 3600) - Math.floor(slot.hourlyGold * slot.productionSeconds / 3600);
            slot.productionSeconds = next;
        }
        return slot;
    });
    quest.schemaVersion = 2;
    quest.lastAccrualUtc = Math.max(now, quest.lastAccrualUtc || 0);
    return { quest, byId };
}

handlers.DB_ChangeDispatch = args => dbCall(() => {
    const stored = dbRead(null);
    const { quest, byId } = dispatchState(stored, timedNow());
    if (typeof args.slot !== 'number' || !Number.isInteger(args.slot) || args.slot < 0 || args.slot >= quest.slots.length) return dbFail('INVALID_QUEST_REQUEST');
    if ((args.expectedRevision || null) !== (quest.revision || null)) return dbFail('QUEST_STATE_CONFLICT');
    const slot = quest.slots[args.slot];
    let delta = 0;
    if (args.action === 'Unlock') {
        if (slot.unlocked || !slot.unlockCost || quest.slots.slice(0, args.slot).some(previous => !previous.unlocked)) return dbFail('QUEST_SLOT_UNAVAILABLE');
        if (dbGetCurrency('GD') < slot.unlockCost) return dbFail('NOT_ENOUGH_GOLD');
        slot.unlocked = true;
        delta = -slot.unlockCost;
    } else {
        if (!slot.unlocked) return dbFail('QUEST_SLOT_UNAVAILABLE');
        switch (args.action) {
            case 'Assign': {
                const hourly = dispatchHourly(byId.get(args.dragonId));
                const loadout = dbParse(dbValue(stored, DB_LOADOUT), null);
                const assigned = quest.slots.some(other => other.dragonId === args.dragonId);
                const equipped = loadout?.entries?.some(entry => entry?.dragonIds?.includes(args.dragonId));
                if (!hourly || assigned || equipped) return dbFail('QUEST_DRAGON_UNAVAILABLE');
                slot.dragonId = args.dragonId;
                slot.hourlyGold = hourly;
                break;
            }
            case 'Recall':
                if (!slot.dragonId) return dbFail('QUEST_DRAGON_UNAVAILABLE');
                slot.dragonId = null;
                slot.hourlyGold = 0;
                break;
            case 'Claim':
                if (slot.accruedGold <= 0) return dbFail('QUEST_REWARD_UNAVAILABLE');
                delta = slot.accruedGold;
                slot.productionSeconds = 0;
                slot.accruedGold = 0;
                break;
            default: return dbFail('INVALID_QUEST_REQUEST');
        }
    }
    quest.revision = args.requestId;
    quest.dispatchSlots = quest.slots.map(current => current.dragonId ?? null);
    return dbExecute(args.requestId, { [DB_QUEST]: JSON.stringify(quest) }, delta ? 'GD' : null, delta,
        { ok: true, code: 'QUEST_UPDATED' });
});
