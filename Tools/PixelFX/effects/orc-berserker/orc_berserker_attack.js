import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Cute orc berserker attack', desc: 'Two-handed overhead greatsword chop and recovery.',
  tags: ['character', 'orc', 'berserker', 'attack'],
  size: [128, 128], origin: [64, 64], fps: 12, duration: 7 / 12,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(1, meta.fps);
