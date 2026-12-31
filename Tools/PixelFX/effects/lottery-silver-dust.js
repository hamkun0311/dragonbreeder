import { fit, Rng } from '../vendor/src/core/index.js';

export const meta = {
  name: 'Lottery silver dust',
  desc: 'Small silver foil flakes scatter from the scratch, tumble down and fade.',
  tags: ['lottery', 'silver', 'dust'],
  size: [64, 50],
  origin: [32, 13],
  duration: 0.4,
  fps: 30,
  loop: false,
  options: { palette: ['#626878', '#949dab', '#c4cbd2', '#eff2f4'], seed: 19 },
};

export function draw(p, t, o) {
  const random = new Rng(o.seed);
  const [edge, gray, silver, highlight] = fit(o.palette, 4);
  for (let i = 0; i < 9; i++) {
    const spread = i - 4;
    const flake = i % 3 === 0;
    const startX = spread * 1.65 + random.range(-0.9, 0.9);
    const startY = random.range(-3, 3) + (flake ? -1 : 2);
    const speedX = spread * 13 + random.range(-5, 5);
    const speedY = flake ? random.range(-28, -11) : random.range(12, 29);
    const fall = flake ? random.range(140, 179) : random.range(90, 140);
    const delay = i % 3 * 0.012;
    const life = random.range(flake ? 0.32 : 0.23, 0.385 - delay);
    const phase = random.range(0, Math.PI * 2);
    const spin = random.range(15, 28);
    const age = t - delay;
    if (age < 0 || age >= life) continue;

    const x = Math.round(startX + speedX * age);
    const y = Math.round(startY + speedY * age + fall * age * age);
    const alpha = Math.min(1, (1 - age / life) * 2.8);
    const face = Math.cos(phase + spin * age);
    const side = face < 0 ? -1 : 1;
    if (flake) {
      p.dot(x, y + 1, edge, alpha);
      p.dot(x + side, y + 1, gray, alpha);
      p.dot(x + side, y, silver, alpha);
      if (Math.abs(face) > 0.4)
        p.dot(x - side, y, face > 0 ? highlight : gray, alpha);
    } else if (Math.abs(face) > 0.45) {
      p.dot(x + side, y, gray, alpha);
    } else {
      p.dot(x, y + 1, gray, alpha);
    }
    p.dot(x, y, face > -0.25 ? silver : gray, alpha);
  }
}
