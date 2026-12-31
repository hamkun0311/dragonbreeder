import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Cute orc wolf rider die', desc: 'Wolf and orc stumble, collapse and hold the fallen pose.',
  tags: ['character', 'orc', 'wolf', 'rider', 'die'],
  size: [128, 128], origin: [64, 64], fps: 8, duration: 7 / 8,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(2, meta.fps);
