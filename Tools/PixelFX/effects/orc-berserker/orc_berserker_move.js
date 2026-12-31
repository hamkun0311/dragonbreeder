import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Cute orc berserker move', desc: 'Heavy walk in iron armor, helmet and greatsword.',
  tags: ['character', 'orc', 'berserker', 'move'],
  size: [128, 128], origin: [64, 64], fps: 10, duration: 8 / 10,
  loop: true, bg: 'none', options: {},
};
export const draw = drawAnimation(0, meta.fps);
