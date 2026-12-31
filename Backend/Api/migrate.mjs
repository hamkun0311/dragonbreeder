import { readFile } from 'node:fs/promises';
import pg from 'pg';
import { adminConnection, apiSecrets } from './config.mjs';

const client = new pg.Client(adminConnection());
await client.connect();
try {
    await client.query('BEGIN');
    await client.query('SELECT pg_advisory_xact_lock(142536475)');
    const role = await client.query("SELECT 1 FROM pg_roles WHERE rolname = 'dragonbreeder_api'");
    if (role.rowCount === 0) {
        await client.query('CREATE ROLE dragonbreeder_api LOGIN');
    }
    // config.mjs accepts only 64 hexadecimal digits. PostgreSQL role DDL has no bind parameters.
    await client.query(`ALTER ROLE dragonbreeder_api PASSWORD '${apiSecrets.API_DB_PASSWORD}'`);
    const schema = await readFile(new URL('./schema.sql', import.meta.url), 'utf8');
    await client.query(schema);
    await client.query('COMMIT');
    console.log('Development game schema ready');
} catch (error) {
    await client.query('ROLLBACK');
    console.error('Schema migration failed:', error.code ?? error.name);
    process.exitCode = 1;
} finally {
    await client.end();
}
