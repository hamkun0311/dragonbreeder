import { readFileSync } from 'node:fs';
import { inflateSync } from 'node:zlib';

// Read the generated, nearest-neighbor-normalized reference without changing it.
const png = readFileSync(new URL('./source.png', import.meta.url));
let width, height;
const parts = [];
for (let at = 8; at < png.length;) {
  const length = png.readUInt32BE(at), type = png.toString('ascii', at + 4, at + 8);
  const bytes = png.subarray(at + 8, at + 8 + length);
  if (type === 'IHDR') {
    width = bytes.readUInt32BE(0); height = bytes.readUInt32BE(4);
    if (bytes[8] !== 8 || bytes[9] !== 6 || bytes[12] !== 0) throw new Error('Expected non-interlaced RGBA8 source');
  }
  if (type === 'IDAT') parts.push(bytes);
  at += length + 12;
}
if (width !== 1024 || height !== 384) throw new Error('FRZZ source must have 8 columns and 3 rows of 128px cells');
const filtered = inflateSync(Buffer.concat(parts)), stride = width * 4;
const rgba = new Uint8Array(stride * height);
function paeth(a, b, c) {
  const p = a + b - c, da = Math.abs(p - a), db = Math.abs(p - b), dc = Math.abs(p - c);
  return da <= db && da <= dc ? a : db <= dc ? b : c;
}
for (let y = 0; y < height; y++) {
  const filter = filtered[y * (stride + 1)];
  if (filter > 4) throw new Error('Unsupported PNG filter');
  for (let x = 0; x < stride; x++) {
    const index = y * stride + x;
    const a = x >= 4 ? rgba[index - 4] : 0, b = y ? rgba[index - stride] : 0;
    const c = y && x >= 4 ? rgba[index - stride - 4] : 0;
    const predictor = [0, a, b, Math.floor((a + b) / 2), paeth(a, b, c)][filter];
    rgba[index] = (filtered[y * (stride + 1) + x + 1] + predictor) & 255;
  }
}

export function drawAnimation(row, fps) {
  return (p, t) => {
    const frame = Math.min(7, Math.floor(t * fps + 1e-6));
    for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
      const at = ((row * 128 + y) * width + frame * 128 + x) * 4;
      if (!rgba[at + 3]) continue;
      const color = rgba[at] | rgba[at + 1] << 8 | rgba[at + 2] << 16 | rgba[at + 3] << 24;
      p.dot(x - 64, y - 64, color);
    }
  };
}
