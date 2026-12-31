import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Green orc attack', desc: 'Eight-frame axe wind-up, chop and recovery.',
  tags: ['character', 'orc', 'attack'], size: [128, 128], origin: [64, 64],
  fps: 12, duration: 7 / 12, loop: false, bg: 'none', options: {},
};
// Character clips retain the last pose; these are not disappearing VFX one-shots.
export const draw = drawAnimation(1, meta.fps);
