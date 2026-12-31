import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Female orc axe thrower attack', desc: 'Wind-up, release a hand axe to the right, recover and rearm.',
  tags: ['character', 'orc', 'female', 'axe-thrower', 'attack'],
  size: [128, 128], origin: [64, 64], fps: 12, duration: 7 / 12,
  loop: false, bg: 'none', options: {},
};
export const draw = drawAnimation(1, meta.fps);
