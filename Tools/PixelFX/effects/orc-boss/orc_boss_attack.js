import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Orc shaman boss attack', desc: 'Mounted rune-hammer lightning cast and recovery.',
  tags: ['character', 'orc', 'boss', 'shaman', 'wolf', 'attack'],
  size: [128, 128], origin: [64, 64], fps: 12, duration: 7 / 12,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(1, meta.fps);
