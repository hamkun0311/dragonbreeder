import { hex, sparkle, Rng } from '../vendor/src/core/index.js';
export const meta={name:'Forge triumph',tags:['forge','success'],size:[200,200],origin:[100,100],duration:.5,fps:60,loop:false,options:{palette:['#fff9cf','#ffd34b','#ff9b35','#55e0c0','#8bcfff','#d5a0ff'],seed:23}};
export function draw(p,t,o){
 const u=t/meta.duration;if(u>=.98)return;const C=o.palette.map(hex),R=new Rng(o.seed),fade=Math.pow(1-u, .65);
 // Open halo leaves the returned equipment visible; gold heralds victory, colored stars rise.
 const r=12+65*(1-Math.pow(1-u,3));
 for(let j=0;j<2;j++) for(let i=0;i<64;i++){const a=i*Math.PI/32;const rr=r-j*3;p.dot(Math.cos(a)*rr,Math.sin(a)*rr*.68,C[j],fade*(j? .5:.8));}
 if(u<.22)for(let i=0;i<8;i++){const a=i*Math.PI/4;p.line(Math.cos(a)*20,Math.sin(a)*20,Math.cos(a)*(24+u*100),Math.sin(a)*(24+u*100),C[0],1-u/.22);}
 for(let i=0;i<42;i++){const a=R.range(0,Math.PI*2),v=R.range(34,78),delay=R.range(0,.12),q=Math.max(0,(u-delay)/(1-delay));if(u<delay)continue;
 const x=Math.cos(a)*v*(.25+q*.75),y=Math.sin(a)*v*(.25+q*.75)-q*q*34;
 sparkle(p,x,y,(i%4===0?4:2)*(1-q*.7),C[i%C.length],C[0],Math.pow(1-q,.8)*.65);}
}
