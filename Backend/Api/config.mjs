import { homedir } from 'node:os';
import { join } from 'node:path';
import { readFileSync } from 'node:fs';
import { parseEnv } from 'node:util';

const configDirectory = join(homedir(), '.config', 'dragonbreeder-dev');
export const apiSecrets = parseEnv(readFileSync(join(configDirectory, 'api.env'), 'utf8'));

for (const name of ['API_TOKEN', 'API_DB_PASSWORD']) {
    if (!/^[a-f0-9]{64}$/.test(apiSecrets[name] ?? '')) {
        throw new Error(`Invalid ${name} in the development API configuration`);
    }
}

export const database = {
    host: '127.0.0.1',
    port: 15432,
    database: 'dragonbreeder_dev',
    connectionTimeoutMillis: 4000,
    statement_timeout: 5000,
};

export function adminConnection() {
    const secrets = parseEnv(readFileSync(join(configDirectory, 'postgres.env'), 'utf8'));
    return { ...database, user: secrets.POSTGRES_USER, password: secrets.POSTGRES_PASSWORD };
}
