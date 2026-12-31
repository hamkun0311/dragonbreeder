// Star glints follow the pinned PixelFX pickup recipes; movement is authored in Unity UI.
import { fit, sparkle } from '../vendor/src/core/index.js';
export const meta = { name:'Currency gold sparkle', desc:'A compact four-point gold star pulses while travelling between a currency header and a transaction button.', tags:['ui','currency','sparkle'], size:[32,32], origin:[16,16], duration:.6, loop:true, fps:20, bg:'dark', options:{palette:['#82400d','#de912a','#ffcb55','#fff0ac','#ffffff'],seed:17}};
export function draw(p,t,o){
 const C=fit(o.palette,5),u=(t%meta.duration)/meta.duration;
 const pulse=.5+.5*Math.cos(u*Math.PI*2);
 sparkle(p,0,0,3+3*pulse,C[2],C[1],.42+.12*pulse);
 p.dot(0,0,C[4]);p.dot(-1,0,C[3]);p.dot(0,-1,C[3]);
 p.dot(-8,-5,C[2],.55+.35*pulse);p.dot(7,6,C[3],.85-.35*pulse);
 if(pulse>.5){p.dot(-9,-5,C[1],.7);p.dot(-8,-6,C[1],.7);}
}
