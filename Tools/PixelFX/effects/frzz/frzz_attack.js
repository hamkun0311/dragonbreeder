import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'FRZZ attack', desc: 'FRZZ winds up, swipes a forepaw and recovers.',
  tags: ['character', 'dragon', 'frzz', 'attack'],
  size: [128, 128], origin: [64, 64], fps: 12, duration: 7 / 12,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(1, meta.fps);
