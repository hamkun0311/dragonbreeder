import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Cute orc wolf rider move', desc: 'Cute green orc warrior riding a running gray wolf.',
  tags: ['character', 'orc', 'wolf', 'rider', 'move'],
  size: [128, 128], origin: [64, 64], fps: 10, duration: 8 / 10,
  loop: true, bg: 'none', options: {},
};
export const draw = drawAnimation(0, meta.fps);
