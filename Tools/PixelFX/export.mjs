import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { dirname, resolve, join, basename } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
const here = dirname(fileURLToPath(import.meta.url));
const vendor = join(here, 'vendor'), root = resolve(here, '../..');
const args = process.argv.slice(2);
const lock = JSON.parse(readFileSync(join(here, 'vendor-lock.json'), 'utf8'));
for (const [name, hash] of Object.entries(lock.sha256)) {
  if (createHash('sha256').update(readFileSync(join(vendor, name))).digest('hex') !== hash)
    throw new Error(`Pinned vendor changed: ${name}. Put custom effects in Tools/PixelFX/effects.`);
}
if (args[0] === '--verify') { console.log(`Verified pixelfx ${lock.version} ${lock.commit}`); process.exit(0); }
const { resolveIds, loadEffect, renderFrames, contactSheet, spriteSheet } = await import('./vendor/tools/lib/fxlib.mjs');
let effects;
if (args[0] === '--file') {
  const path = resolve(args[1]), mod = await import(pathToFileURL(path));
  if (!mod.meta || (!mod.draw && !mod.create)) throw new Error('Custom effect requires meta and draw/create');
  const meta = { fps: 30, bg: 'dark', loop: false, duration: 1, tags: [], options: {}, ...mod.meta };
  effects = [{ id: `custom/${basename(path, '.js')}`, mod: { ...mod, meta }, meta }]; args.splice(0, 2);
} else {
  const query = args.shift();
  if (!query) throw new Error('Usage: node Tools/PixelFX/export.mjs <id|category|pattern> [--seed N] [--fps N] [--opts JSON] OR --file path');
  const ids = resolveIds([query]);
  if (!ids.length) throw new Error(`No effects matched ${query}`);
  effects = await Promise.all(ids.map(id => loadEffect(id)));
}
const flags = {};
while (args.length) {
  const key = args.shift();
  if (!['--seed', '--fps', '--opts'].includes(key) || !args.length) throw new Error(`Invalid option ${key}`);
  flags[key] = args.shift();
}
for (const key of ['--seed', '--fps']) if (key in flags && (!Number.isFinite(+flags[key]) || (key === '--fps' && +flags[key] <= 0))) throw new Error(`Invalid ${key}`);
for (const fx of effects) {
  if (!/^[a-z0-9_-]+\/[a-z0-9_-]+$/i.test(fx.id)) throw new Error('Invalid effect id');
  const r = renderFrames(fx, { actor: false, seed: flags['--seed'] === undefined ? undefined : +flags['--seed'], fps: flags['--fps'] === undefined ? undefined : +flags['--fps'], options: flags['--opts'] ? JSON.parse(flags['--opts']) : undefined });
  const name = fx.id.split('/')[1], sheet = spriteSheet(fx, r, name);
  sheet.json.meta.pixelfx.provenance = { commit: lock.commit, version: lock.version, options: flags };
  const out = join(root, 'Assets/_DragonBreeder/Art/PixelFX', fx.id), preview = join(here, 'records', fx.id);
  mkdirSync(out, { recursive: true }); mkdirSync(preview, { recursive: true });
  writeFileSync(join(out, `${name}.png`), sheet.png);
  writeFileSync(join(out, `${name}.json`), JSON.stringify(sheet.json, null, 2) + '\n');
  writeFileSync(join(preview, 'contact.png'), contactSheet(fx, r));
  console.log(`${fx.id}: ${r.n} frames -> ${out}`);
}
