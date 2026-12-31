import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'FRZZ die', desc: 'FRZZ stumbles, folds the wings and holds a cute fainted pose.',
  tags: ['character', 'dragon', 'frzz', 'die'],
  size: [128, 128], origin: [64, 64], fps: 8, duration: 7 / 8,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(2, meta.fps);
