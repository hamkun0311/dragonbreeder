import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Female orc axe thrower move', desc: 'Cute female orc walking with her hand axe.',
  tags: ['character', 'orc', 'female', 'axe-thrower', 'move'],
  size: [128, 128], origin: [64, 64], fps: 10, duration: 8 / 10,
  loop: true, bg: 'none', options: {},
};
export const draw = drawAnimation(0, meta.fps);
