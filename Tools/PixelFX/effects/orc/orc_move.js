import { drawAnimation } from './source.mjs';
export const meta = {
  name: 'Green orc move', desc: 'Eight-frame right-facing chibi orc walk cycle.',
  tags: ['character', 'orc', 'move'], size: [128, 128], origin: [64, 64],
  fps: 10, duration: .8, loop: true, bg: 'none', options: {},
};
export const draw = drawAnimation(0, meta.fps);
