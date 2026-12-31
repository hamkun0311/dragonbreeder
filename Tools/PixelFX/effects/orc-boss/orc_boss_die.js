import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Orc shaman boss die', desc: 'Shaman and black wolf collapse, holding the fallen pose.',
  tags: ['character', 'orc', 'boss', 'shaman', 'wolf', 'die'],
  size: [128, 128], origin: [64, 64], fps: 8, duration: 7 / 8,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(2, meta.fps);
