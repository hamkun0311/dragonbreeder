import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Cute orc wolf rider attack', desc: 'Coordinated wolf lunge and mounted axe chop.',
  tags: ['character', 'orc', 'wolf', 'rider', 'attack'],
  size: [128, 128], origin: [64, 64], fps: 12, duration: 7 / 12,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(1, meta.fps);
