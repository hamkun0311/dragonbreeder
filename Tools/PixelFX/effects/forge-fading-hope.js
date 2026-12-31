import { hex, sparkle, Rng } from '../vendor/src/core/index.js';
export const meta={name:'Forge fading hope',tags:['forge','failure'],size:[200,200],origin:[100,100],duration:.35,fps:60,loop:false,options:{palette:['#b4c0db','#7686ad','#575878','#39364f'],seed:41}};
export function draw(p,t,o){const u=t/meta.duration;if(u>=.98)return;const C=o.palette.map(hex),R=new Rng(o.seed),fade=Math.pow(1-u,.8);
 // A broken, contracting halo and falling cool fragments; no invented destruction of the item.
 for(let k=0;k<8;k++){const a=k*Math.PI/4+.12,r=52-27*u;for(let j=0;j<7;j++){const g=a+j*.038;p.dot(Math.cos(g)*r,Math.sin(g)*r*.7+u*u*22,C[k%3],fade*.8);}}
 for(let i=0;i<26;i++){const x=R.range(-53,53),y=R.range(-38,25)+u*u*39,drift=R.range(-8,8)*u;const c=C[i%4];p.poly([[x+drift,y],[x+drift+3,y+1],[x+drift+1,y+4+u*3]],c,fade);if(i%7===0)sparkle(p,x+drift,y,2*(1-u),C[0],C[1],fade*.28);}
}
