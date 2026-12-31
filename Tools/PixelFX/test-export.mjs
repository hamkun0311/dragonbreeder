import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { readFileSync, readdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { dirname, join, resolve } from 'node:path';
import { allIds } from './vendor/tools/lib/fxlib.mjs';
const here = dirname(fileURLToPath(import.meta.url)), root = resolve(here, '../..');
const run = (...args) => spawnSync(process.execPath, [join(here, 'export.mjs'), ...args], { cwd: root, encoding: 'utf8' });
assert.equal(allIds().length, 244, 'complete pinned catalog');
assert.equal(run('--verify').status, 0);
assert.notEqual(run('missing/not-an-effect').status, 0, 'unmatched ID must not silently succeed');
assert.notEqual(run('fire/torch', '--fps', '0').status, 0, 'invalid FPS rejected');
assert.equal(run('fire/torch', '--seed', '4').status, 0);
const png = join(root, 'Assets/_DragonBreeder/Art/PixelFX/fire/torch/torch.png');
const hash = () => createHash('sha256').update(readFileSync(png)).digest('hex');
const first = hash();
assert.equal(run('fire/torch', '--seed', '4').status, 0);
assert.equal(hash(), first, 'same seed produces identical PNG');
const data = JSON.parse(readFileSync(png.replace(/png$/, 'json'), 'utf8'));
assert.equal(data.frames.length, 60); assert.equal(data.meta.pixelfx.loop, true);
assert.deepEqual(data.meta.pixelfx.pivot, [36, 94]);
for (const f of data.frames) {
  assert.ok(f.duration > 0 && f.frame.x + f.frame.w <= data.meta.size.w && f.frame.y + f.frame.h <= data.meta.size.h);
}
const fonts = readdirSync(join(here, 'vendor'), { recursive: true }).filter(p => /\.(ttf|otf|woff2?)$/i.test(p));
assert.deepEqual(fonts, [], 'no font binaries included');
console.log('PASS: 244 effects, integrity, invalid input, deterministic export, 60-frame metadata, no fonts');
