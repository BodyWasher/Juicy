"""Builds Animators/cursor_item_animator.html: tuner for the cursor item physics (Assets/Animations/cursor_item.json)."""
import base64
import io
import json
import os

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, '..', '..'))
SPRITES = os.path.join(ROOT, 'Private', 'Sprites')
OUT = os.path.join(ROOT, 'Animators', 'cursor_item_animator.html')
PRESET = os.path.join(ROOT, 'Assets', 'Animations', 'cursor_item.json')

ITEMS = [('Sword', 'Item_4'), ('Pickaxe', 'Item_1'), ('Hammer', 'Item_7'), ('Life Crystal', 'Item_29'), ('Potion', 'Item_28'), ('Eye', 'Item_43'), ('Block', 'Item_2')]


def uri(name):
    im = Image.open(os.path.join(SPRITES, name + '.png')).convert('RGBA')
    buf = io.BytesIO()
    im.save(buf, 'PNG')
    return 'data:image/png;base64,' + base64.b64encode(buf.getvalue()).decode()


HTML = r'''<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>Juicy! Cursor item</title>
<link href="https://fonts.googleapis.com/css2?family=Rubik:wght@400;500;700&family=JetBrains+Mono:wght@500;700&display=swap" rel="stylesheet">
<style>
:root{color-scheme:light dark;--bg:light-dark(#eef0f4,#12141b);--panel:light-dark(#ffffff,#1a1d27);--line:light-dark(#d6dae3,#2a2f3d);--text:light-dark(#1b1e27,#e7e9f0);--dim:light-dark(#69708a,#8a91a8);--acc:#ff8a1f;--field:light-dark(#f4f5f8,#11131a)}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.4 Rubik,system-ui,sans-serif;display:flex;height:100vh}
#side{width:380px;padding:16px;overflow:auto;background:var(--panel);border-right:1px solid var(--line)}
h1{font-size:18px;margin:0 0 6px}p.hint{color:var(--dim);margin:0 0 14px;font-size:13px}
.row{margin:0 0 12px}.row label{display:flex;justify-content:space-between;gap:8px}.row small{color:var(--dim);display:block;font-size:12px}
.row input[type=range]{width:100%}.row input[type=number]{width:72px;background:var(--field);color:var(--text);border:1px solid var(--line);border-radius:4px;padding:2px 4px}
h2{font-size:13px;text-transform:uppercase;letter-spacing:.06em;color:var(--acc);margin:18px 0 8px}
button,select{background:var(--field);color:var(--text);border:1px solid var(--line);border-radius:9px;padding:6px 12px;cursor:pointer;font:inherit}
button:hover{border-color:var(--acc)}.btns{display:flex;flex-wrap:wrap;gap:6px;margin:8px 0}
.items button.on{border-color:var(--acc);background:light-dark(#fff1e3,#3a2614)}
textarea{width:100%;height:120px;background:var(--field);color:var(--text);border:1px solid var(--line);border-radius:4px;font:12px monospace}
#main{flex:1;position:relative;display:flex;flex-direction:column}
#bar{display:flex;gap:12px;align-items:center;padding:8px 12px;border-bottom:1px solid var(--line);flex-wrap:wrap}
#bar label{display:flex;gap:6px;align-items:center}
canvas{flex:1;width:100%;cursor:none;image-rendering:pixelated;background:#2a3b5c}
#info{position:absolute;right:10px;bottom:10px;color:var(--dim);font:12px monospace;background:#0008;padding:4px 8px;border-radius:4px}
</style></head><body>
<div id="side">
<h1><b style="color:var(--acc)">Juicy!</b> Cursor item</h1>
<p class="hint">Physics of the item you hold with the mouse in the inventory. These are spring settings, not keys: move the mouse over the field on the right and the item hangs from the cursor like in game. Move left and the item tilts left with its bottom swinging right; stop and it sways and settles. Field scale matches the game’s UI scale: at 1× the item behaves like in game at 100% UI, at 2× like at 200% (the mouse is slower there, so the physics is weaker). Strength is the slider from the mod config and isn’t saved to the file. When you’re done, use Download JSON.</p>
<div class="items btns" id="items"></div>
<div id="params"></div>
<h2>File</h2>
<div class="btns"><button id="dl">Download JSON</button><button id="copy">Copy</button><button id="load">Load from box</button><button id="reset">Reset to defaults</button></div>
<textarea id="json" spellcheck="false"></textarea>
</div>
<div id="main">
<div id="bar">
<label>Scale <select id="zoom"><option value="1" selected>1×</option><option value="2">2×</option><option value="3">3×</option></select></label>
<label>Strength <input type="range" id="strength" min="0" max="2" step="0.05" value="1"><span id="strengthV">1</span></label>
<label><input type="checkbox" id="auto"> Auto swing</label>
<label><input type="checkbox" id="showPivot"> Grab point</label>
</div>
<canvas id="cv"></canvas>
<div id="info"></div>
</div>
<script>
const ITEMS = __ITEMS__;
const PRESET = __PRESET__;
const PARAMS = [
 {h:'Tilt'},
 {k:'tilt',l:'Tilt from speed',d:'degrees per pixel/frame of horizontal cursor speed',min:0,max:5,step:0.05},
 {k:'maxTilt',l:'Max tilt',d:'degrees, it won’t tilt further',min:0,max:90,step:1},
 {k:'stiffness',l:'Stiffness',d:'how fast the tilt catches up to the target angle; higher is snappier and sways faster',min:10,max:1500,step:5},
 {k:'damping',l:'Damping',d:'lower sways longer after stopping, higher doesn’t sway',min:0,max:80,step:0.5},
 {k:'smooth',l:'Speed smoothing',d:'seconds; removes jitter from uneven mouse movement',min:0.005,max:0.2,step:0.005},
 {h:'Stretch'},
 {k:'stretch',l:'Stretch from speed',d:'per pixel/frame of speed; stretches along the movement and squashes across it (looks like resizing), 0 is off',min:0,max:0.03,step:0.0005},
 {k:'maxStretch',l:'Max stretch',d:'0.12 = at most +12% along and −11% across',min:0,max:0.5,step:0.01},
 {h:'Lag'},
 {k:'follow',l:'Follow strength',d:'stiffness of the spring pulling the item to the cursor',min:50,max:4000,step:10},
 {k:'followDamping',l:'Follow damping',d:'lower is bouncy, higher glides in',min:0,max:150,step:1},
 {k:'maxLag',l:'Max lag',d:'pixels; the item won’t fall further behind than this, 0 is no lag',min:0,max:40,step:0.5},
 {h:'Grab'},
 {k:'grab0',l:'Grab point X',d:'pixels from the cursor tip; the item swings around this point',min:-10,max:40,step:1},
 {k:'grab1',l:'Grab point Y',d:'0,0 is the cursor tip; the item is drawn down and right of it',min:-10,max:40,step:1},
];
const STORE = 'juicy_cursor_item';
let P = load();
function load(){try{const s=JSON.parse(localStorage.getItem(STORE));if(s&&s.tilt!==undefined)return s}catch(e){}return JSON.parse(JSON.stringify(PRESET))}
function save(){localStorage.setItem(STORE,JSON.stringify(P));document.getElementById('json').value=JSON.stringify(out(),null,1)}
function get(k){return k==='grab0'?P.grab[0]:k==='grab1'?P.grab[1]:P[k]}
function set(k,v){if(k==='grab0')P.grab[0]=v;else if(k==='grab1')P.grab[1]=v;else P[k]=v}
function out(){return {format:'juicy-physics',version:1,tool:'cursor_item',tilt:P.tilt,maxTilt:P.maxTilt,stiffness:P.stiffness,damping:P.damping,smooth:P.smooth,stretch:P.stretch,maxStretch:P.maxStretch,follow:P.follow,followDamping:P.followDamping,maxLag:P.maxLag,grab:[P.grab[0],P.grab[1]]}}
const box=document.getElementById('params');
function buildParams(){box.innerHTML='';for(const p of PARAMS){if(p.h){const h=document.createElement('h2');h.textContent=p.h;box.appendChild(h);continue}
 const r=document.createElement('div');r.className='row';r.innerHTML=`<label><span>${p.l}</span><input type="number" step="${p.step}"></label><input type="range" min="${p.min}" max="${p.max}" step="${p.step}"><small>${p.d}</small>`;
 const n=r.querySelector('input[type=number]'),s=r.querySelector('input[type=range]');n.value=s.value=get(p.k);
 s.oninput=()=>{n.value=s.value;set(p.k,+s.value);save()};n.oninput=()=>{if(n.value==='')return;s.value=n.value;set(p.k,+n.value);save()};box.appendChild(r)}}
buildParams();save();
document.getElementById('dl').onclick=()=>{const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([JSON.stringify(out(),null,1)],{type:'application/json'}));a.download='cursor_item.json';a.click()};
document.getElementById('copy').onclick=()=>navigator.clipboard.writeText(JSON.stringify(out(),null,1));
document.getElementById('load').onclick=()=>{try{const j=JSON.parse(document.getElementById('json').value);P={...JSON.parse(JSON.stringify(PRESET)),...j};buildParams();save()}catch(e){alert('Not JSON: '+e.message)}};
document.getElementById('reset').onclick=()=>{P=JSON.parse(JSON.stringify(PRESET));buildParams();save()};
const imgs=ITEMS.map(([n,id,src])=>{const i=new Image();i.src=src;return i});
let item=0;const ib=document.getElementById('items');
ITEMS.forEach(([n],i)=>{const b=document.createElement('button');b.textContent=n;b.onclick=()=>{item=i;[...ib.children].forEach((c,j)=>c.classList.toggle('on',j===i));fresh=true};ib.appendChild(b)});ib.children[0].classList.add('on');
const cv=document.getElementById('cv'),ctx=cv.getContext('2d'),info=document.getElementById('info');
const strengthEl=document.getElementById('strength');strengthEl.oninput=()=>document.getElementById('strengthV').textContent=strengthEl.value;
let zoom=1;document.getElementById('zoom').onchange=e=>{zoom=+e.target.value;fresh=true};
let mouse={x:200,y:150},inside=false,fresh=true;
cv.addEventListener('mousemove',e=>{const r=cv.getBoundingClientRect();mouse.x=(e.clientX-r.left)/zoom;mouse.y=(e.clientY-r.top)/zoom;inside=true});
cv.addEventListener('mouseleave',()=>inside=false);
let vel={x:0,y:0},lag={x:0,y:0},lagV={x:0,y:0},angle=0,spin=0,t0=performance.now(),autoT=0;
const STEP=1/120;
function step(dt,m){
 if(fresh){fresh=false;lag={...m};vel={x:0,y:0};lagV={x:0,y:0};angle=spin=0;dt=0}
 if(dt>0){const k=+strengthEl.value,lim=P.maxTilt*Math.PI/180,blend=1-Math.exp(-STEP/Math.max(P.smooth,0.001));
  for(let left=dt;left>0;left-=STEP){const h=Math.min(STEP,left);
   lagV.x+=(P.follow*(m.x-lag.x)-P.followDamping*lagV.x)*h;lagV.y+=(P.follow*(m.y-lag.y)-P.followDamping*lagV.y)*h;
   lag.x+=lagV.x*h;lag.y+=lagV.y*h;
   const f=blend*h/STEP;vel.x+=(lagV.x-vel.x)*f;vel.y+=(lagV.y-vel.y)*f;
   const target=Math.max(-lim,Math.min(lim,vel.x/60*P.tilt*k*Math.PI/180));
   spin+=(P.stiffness*(target-angle)-P.damping*spin)*h;angle+=spin*h}}
}
function drawSlot(x,y){ctx.fillStyle='rgba(63,82,151,.75)';ctx.strokeStyle='rgba(20,25,60,.9)';ctx.lineWidth=2;ctx.beginPath();ctx.roundRect(x,y,52,52,6);ctx.fill();ctx.stroke()}
function drawCursor(x,y){ctx.save();ctx.translate(x,y);ctx.beginPath();ctx.moveTo(0,0);ctx.lineTo(0,14);ctx.lineTo(4,10);ctx.lineTo(7,16);ctx.lineTo(9,15);ctx.lineTo(6,9);ctx.lineTo(11,9);ctx.closePath();ctx.fillStyle='#ff8ac0';ctx.fill();ctx.strokeStyle='#000';ctx.lineWidth=1;ctx.stroke();ctx.restore()}
function frame(now){
 const dt=Math.min((now-t0)/1000,0.05);t0=now;
 const W=cv.clientWidth,H=cv.clientHeight;if(cv.width!==W||cv.height!==H){cv.width=W;cv.height=H}
 let m=mouse;
 if(document.getElementById('auto').checked){autoT+=dt;const w=W/zoom,h=H/zoom,ph=autoT%3,e=0.5-0.5*Math.cos(Math.PI*Math.min(1,ph/0.8)),go=(autoT%6)<3;
  m={x:w*0.25+w*0.45*(go?e:1-e),y:h*0.45};mouse=m}
 step(dt,m);
 ctx.setTransform(1,0,0,1,0,0);ctx.clearRect(0,0,W,H);ctx.imageSmoothingEnabled=false;
 ctx.setTransform(zoom,0,0,zoom,0,0);
 for(let r=0;r<4;r++)for(let c=0;c<10;c++)drawSlot(20+c*56,20+r*56);
 const k=+strengthEl.value,speed=Math.hypot(vel.x,vel.y),st=Math.min(speed/60*P.stretch*k,P.maxStretch),dir=speed>0?Math.atan2(vel.y,vel.x):0;
 const px=m.x+P.grab[0],py=m.y+P.grab[1];let ox=lag.x-m.x,oy=lag.y-m.y;const ol=Math.hypot(ox,oy),ml=P.maxLag*k;if(ol>ml){ox=ml>0?ox/ol*ml:0;oy=ml>0?oy/ol*ml:0}
 const im=imgs[item];
 ctx.save();ctx.translate(px+ox,py+oy);ctx.rotate(angle);ctx.rotate(dir);ctx.scale(1+st,1/(1+st));ctx.rotate(-dir);ctx.translate(-px,-py);
 if(im.complete){const f=Math.min(1,32/Math.max(im.width,im.height));const w=im.width*f,h=im.height*f;ctx.drawImage(im,m.x+26-w/2,m.y+26-h/2,w,h)}
 ctx.restore();
 if(document.getElementById('showPivot').checked){ctx.fillStyle='#f0a63a';ctx.fillRect(px+ox-1.5,py+oy-1.5,3,3)}
 if(inside||document.getElementById('auto').checked)drawCursor(m.x,m.y);
 info.textContent=`tilt ${(angle*180/Math.PI).toFixed(1)}°  stretch ${(st*100).toFixed(1)}%  lag ${Math.hypot(ox,oy).toFixed(1)}px  speed ${(speed/60).toFixed(1)} px/frame`;
 requestAnimationFrame(frame)}
requestAnimationFrame(frame);
</script></body></html>
'''


def build():
    items = [[n, i, uri(i)] for n, i in ITEMS]
    preset = json.load(open(PRESET))
    out = HTML.replace('__ITEMS__', json.dumps(items, ensure_ascii=False)).replace('__PRESET__', json.dumps(preset))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    open(OUT, 'w').write(out)
    print('ok', OUT, len(out))


if __name__ == '__main__':
    build()
