// Generates the original isometric illustration used by the Nova website.
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const out = [];
const add = s => out.push(s);
let seed = 4183;
function rand() { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; }
const point = (i, j, z) => [390 + (i-j)*12, 91 + (i+j)*6 - z*9];
const points = a => a.map(p => p.map(n => n.toFixed(1)).join(',')).join(' ');
function poly(p, fill, extra = '') { add(`<polygon points="${points(p)}" fill="${fill}" ${extra}/>`); }
function shade(hex, factor) {
  const n = parseInt(hex.slice(1), 16);
  return '#' + [n>>16, (n>>8)&255, n&255].map(v => Math.min(255, Math.round(v*factor)).toString(16).padStart(2,'0')).join('');
}
function box(i,j,z,w,d,h,c) {
  const a=point(i,j,z+h), b=point(i+w,j,z+h), e=point(i+w,j+d,z+h), f=point(i,j+d,z+h);
  poly([b,e,point(i+w,j+d,z),point(i+w,j,z)],shade(c,.68));
  poly([f,e,point(i+w,j+d,z),point(i,j+d,z)],shade(c,.83));
  poly([a,b,e,f],c);
}
add('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 780 550" role="img" aria-label="Nova blok dünyası çizimi">');
add('<defs><radialGradient id="h"><stop stop-color="#65d8ae" stop-opacity=".19"/><stop offset="1" stop-color="#65d8ae" stop-opacity="0"/></radialGradient><filter id="gl"><feGaussianBlur stdDeviation="5"/></filter><linearGradient id="p" x2="1" y2="1"><stop stop-color="#d5fff2"/><stop offset=".45" stop-color="#52e3c4"/><stop offset="1" stop-color="#439fae"/></linearGradient></defs>');
add('<ellipse cx="400" cy="300" rx="365" ry="245" fill="url(#h)"/>');
for(let k=0;k<115;k++) {
  const x=18+rand()*744,y=12+rand()*490,r=rand()>.94?1.8:.7;
  add(`<circle cx="${x.toFixed(1)}" cy="${y.toFixed(1)}" r="${r}" fill="#b9e8da" opacity="${(.13+rand()*.43).toFixed(2)}"/>`);
}
add('<g fill="none" stroke="#6ba58e"><ellipse cx="390" cy="300" rx="350" ry="113" transform="rotate(-16 390 300)" opacity=".22"/><ellipse cx="390" cy="300" rx="368" ry="124" transform="rotate(-16 390 300)" opacity=".10" stroke-dasharray="3 8"/></g>');
const cells = new Map();
const key=(i,j)=>i+','+j;
for(let i=0;i<26;i++) for(let j=0;j<24;j++) {
  const r=Math.pow((i-12.5)/13,2)+Math.pow((j-11.5)/11.7,2);
  if(r>1 + .045*Math.sin(i*2+j)) continue;
  const peak=10*Math.exp(-((i-10)**2/22+(j-10)**2/19));
  const ridge=4*Math.exp(-((i-16)**2/15+(j-8)**2/22));
  const z=Math.max(0,Math.round(1.2+3*(1-r)+peak+ridge+Math.sin(i*.9)*.4+Math.cos(j*1.1)*.35));
  cells.set(key(i,j),{i,j,z,r});
}
const ordered=[...cells.values()].sort((a,b)=>(a.i+a.j)-(b.i+b.j)||a.i-b.i);
for(const {i,j,z,r} of ordered) {
  const a=point(i,j,z), b=point(i+1,j,z), c=point(i+1,j+1,z), d=point(i,j+1,z);
  const bottom=-4-Math.round((1-r)*5);
  const right=cells.get(key(i+1,j)), front=cells.get(key(i,j+1));
  const stone=z>=9, snow=z>=12;
  const col=snow?'#c4e4d9':stone?'#608b81':['#64a97c','#71b383','#79b989','#69ab80'][Math.floor(rand()*4)];
  if(!right||right.z<z) {
    const low=right?right.z:bottom;
    poly([b,c,point(i+1,j+1,low),point(i+1,j,low)],shade('#52776a',.74));
    if(!right) poly([b,c,point(i+1,j+1,z-1),point(i+1,j,z-1)],shade(col,.73));
  }
  if(!front||front.z<z) {
    const low=front?front.z:bottom;
    poly([d,c,point(i+1,j+1,low),point(i,j+1,low)],shade('#52776a',.94));
    if(!front) poly([d,c,point(i+1,j+1,z-1),point(i,j+1,z-1)],shade(col,.88));
  }
  poly([a,b,c,d],col,'stroke="#182f28" stroke-opacity=".16" stroke-width=".45"');
  if(!stone && r<.83 && rand()>.76 && !(i>9&&i<16&&j>8&&j<15)) {
    const x=i+.22,y=j+.22;
    box(x+.12,y+.12,z,.20,.20,1.15,'#76674e');
    box(x-.06,y-.06,z+.75,.60,.60,.68,'#41956b');
    box(x+.02,y+.02,z+1.40,.44,.44,.57,'#58ad79');
    box(x+.10,y+.10,z+1.95,.28,.28,.45,'#70c68b');
  }
  if(i===13&&j===11) {
    const [x,y]=point(i+.4,j+.4,z);
    add(`<g transform="translate(${x.toFixed(1)} ${y.toFixed(1)})"><path d="M-24 1V-55L0-75 24-55V1" fill="none" stroke="#5cffe0" stroke-width="9" opacity=".48" filter="url(#gl)"/><path d="M-24 1V-55L0-75 24-55V1L17 5V-50L0-65-17-50V5Z" fill="url(#p)" stroke="#a9ffe3" stroke-width="1"/><path d="M-17-50 0-65 17-50V0L-17 5Z" fill="#3acfb8" opacity=".19"/><path d="M-10-15 0-30 9-15 0-1Z" fill="#a1ffe1" opacity=".7"/><path d="M-23-43 -17-39 M17-39 24-43 M-24-20 -17-16 M17-16 24-20" stroke="#247c6b" stroke-width="2"/></g>`);
  }
}
add('</svg>');
writeFileSync(fileURLToPath(new URL('./assets/nova-world.svg',import.meta.url)),out.join('\n'));
