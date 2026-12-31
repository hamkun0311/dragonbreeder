import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Orc shaman boss move', desc: 'Cute orc shaman boss riding a black wolf.',
  tags: ['character', 'orc', 'boss', 'shaman', 'wolf', 'move'],
  size: [128, 128], origin: [64, 64], fps: 10, duration: 8 / 10,
  loop: true, bg: 'none', options: {},
};
export const draw = drawAnimation(0, meta.fps);
