import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Female orc axe thrower die', desc: 'Stagger, fall and hold the final prone pose.',
  tags: ['character', 'orc', 'female', 'axe-thrower', 'die'],
  size: [128, 128], origin: [64, 64], fps: 8, duration: 7 / 8,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(2, meta.fps);
