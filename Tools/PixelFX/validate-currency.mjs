import assert from 'node:assert/strict';
import {createFrame,clearFrame,painterFor} from './vendor/src/core/index.js';
import * as gold from './effects/currency-spark-gold.js';
import * as ruby from './effects/currency-spark-ruby.js';
const render=(fx,t,palette=fx.meta.options.palette)=>{
 const f=createFrame(80,80,-24,-24),p=painterFor(clearFrame(f));p.place(...fx.meta.origin);fx.draw(p,t,{...fx.meta.options,palette});return f;
};
for(const fx of [gold,ruby]){
 assert.deepEqual([...render(fx,0).color],[...render(fx,fx.meta.duration).color],'loop seam');
 for(let i=0;i<12;i++){
  const t=i/20,a=render(fx,t),b=render(fx,t);
  assert.deepEqual(a.color,b.color,'deterministic pixels');assert.deepEqual(a.light,b.light,'deterministic glow');
  assert.ok(a.color.some(c=>c>>>24),'empty frame');
  a.color.forEach((c,j)=>{if(c>>>24)assert.ok(j%80>=24&&j%80<56&&Math.floor(j/80)>=24&&Math.floor(j/80)<56,'canvas spill');});
  render(fx,t,['#201020','#a04060','#ffffff']);
 }
}
for(let i=0;i<12;i++)assert.deepEqual([...render(gold,i/20).color].map(c=>c>>>24),[...render(ruby,i/20).color].map(c=>c>>>24),'gold/ruby motion differs');
console.log('Currency PixelFX passed: deterministic frames, loop seam, bounds, short palettes and matching gold/ruby motion.');
