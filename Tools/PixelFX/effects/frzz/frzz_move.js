import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'FRZZ move', desc: 'FRZZ walks with a small wing and tail sway.',
  tags: ['character', 'dragon', 'frzz', 'move'],
  size: [128, 128], origin: [64, 64], fps: 10, duration: 8 / 10,
  loop: true, bg: 'none', options: {},
};
export const draw = drawAnimation(0, meta.fps);
