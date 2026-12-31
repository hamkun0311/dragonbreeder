const quotas = {
    read: { rate: 30, capacity: 60 },
    write: { rate: 10, capacity: 20 },
};
const readCommands = new Set(['DB_LocalStateRules', 'DB_ShopState', 'DB_ShopPreview', 'DB_PreviewDragonGrowth', 'DB_PreviewEquipmentSale']);
const idleTimeoutMs = 60_000;

export function runtimeRateBucket(command) {
    return readCommands.has(command) ? 'read' : 'write';
}

export function createAccountRateLimit(mode, now = () => performance.now()) {
    if (mode === 'off') return () => 0;
    if (mode !== 'account') throw new Error('API_RATE_LIMIT_MODE must be off or account');

    const accounts = new Map();
    let nextCleanup = 0;
    // Returns the Retry-After delay in seconds, or zero when accepted.
    return (accountId, bucket) => {
        const time = now();
        if (time >= nextCleanup) {
            for (const [id, account] of accounts) {
                if (time - account.lastSeen >= idleTimeoutMs) accounts.delete(id);
            }
            nextCleanup = time + idleTimeoutMs;
        }

        let account = accounts.get(accountId);
        if (!account) {
            account = { lastSeen: time, read: { tokens: quotas.read.capacity, updatedAt: time },
                write: { tokens: quotas.write.capacity, updatedAt: time } };
            accounts.set(accountId, account);
        }
        account.lastSeen = time;
        const state = account[bucket];
        const { rate, capacity } = quotas[bucket];
        state.tokens = Math.min(capacity, state.tokens + (time - state.updatedAt) * rate / 1000);
        state.updatedAt = time;
        if (state.tokens < 1) return Math.ceil((1 - state.tokens) / rate);
        state.tokens -= 1;
        return 0;
    };
}
