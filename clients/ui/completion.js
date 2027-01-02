import { bowlGlyph, geometry } from './artwork.js';
import { root, scrollArea, shade } from './view.js';
const motionOK=()=>!matchMedia('(prefers-reduced-motion: reduce)').matches;

const limit=(n,min=0,max=1)=>Math.max(min,Math.min(max,n));
const step=(p,a,b)=>limit((p-a)/(b-a));
const ease=t=>t*t*(3-2*t);
const fade=(p,a,b)=>ease(step(p,a,b));
const mix=(a,b,t)=>a+(b-a)*t;
const round=n=>Math.round(n*100)/100;
function attrs(el,values){
  for(const key in values)el.setAttribute(key,typeof values[key]==='number'?round(values[key]):values[key]);
}
function circle(el,cx,cy,r,opacity=1){
  attrs(el,{cx,cy,r:Math.max(0,r),opacity});
}
function waterline(g,p){
  const depth=g.bottom-g.top;
  const t=step(p,.16,.805);
  // A falling drop excites a damped standing wave. The contact edges stay higher than the middle.
  const fill=.67*t+.33*ease(t);
  const height=g.bottom+1.65-(depth+3.4)*fill;
  const envelope=Math.pow(Math.max(0,Math.sin(Math.PI*t)),.77);
  const amplitude=depth*envelope;
  const tilt=.102*Math.sin(3.75*Math.PI*t-.8);
  const bowl=.15*(1-.45*t);
  const ripple=.032*Math.sin(6*Math.PI*t);
  const y=(x,far=false)=>{
    const u=limit((x-g.cx)/g.half,-1,1);
    const curve=bowl*(.33-u*u);
    const v=far?-tilt*.62:tilt;
    const wave=ripple*Math.cos(2.8*u+8*t+(far?2:0));
    return height+amplitude*(curve+v*u+wave-(far ? .074 : 0));
  };
  return {y,envelope};
}
function wavePath(y,far=false,start=0,end=48){
  const section=(end-start)/16;
  let d='M'+round(start)+' '+round(y(start,far));
  for(let i=1;i<=16;i++){
    const x=start+i*section;
    d+='L'+round(x)+' '+round(y(x,far));
  }
  return d;
}
function pour(nodes,g,p){
  const {cx,top,bottom,half}=g;
  const {y,envelope}=waterline(g,p);
  const surface=wavePath(y),back=wavePath(y,true);
  // Trim the unfilled stroke at the same moving surface to avoid a double outline.
  const contour=Array.from({length:17},(_,i)=>round(i*6.25)+'% '+round((y(i*3)+.25)*100/48)+'%');
  // Percentages on <use> otherwise resolve against each object's bounds. The liquid uses the SVG viewBox.
  const clip=p<=.16?'none':'polygon(0 0,'+contour.join(',')+',100% 0) view-box';
  const gleam=wavePath(y,false,cx-half*.72,cx-half*.34);
  const fall=step(p,.03,.212),impact=fade(p,.18,.249);
  const radius=half*.15*fade(p,.025,.113)*(1-impact);
  const cy=mix(top-1,bottom-1.6,fall*fall);
  const dy=radius*(1.16+.42*fall);
  const drop=`M${cx} ${cy-dy*1.6} C${cx-radius*.25} ${cy-dy*.61} ${cx-radius} ${cy-dy*.41} ${cx-radius} ${cy}
    C${cx-radius} ${cy+dy*1.3} ${cx+radius} ${cy+dy*1.3} ${cx+radius} ${cy}
    C${cx+radius} ${cy-dy*.41} ${cx+radius*.25} ${cy-dy*.61} ${cx} ${cy-dy*1.6}Z`;
  for(const n of nodes){
    n.outline.style.clipPath=clip;
    attrs(n.rim,{d:back+' V52H0Z'});
    attrs(n.color,{d:surface+' V52H0Z'});
    attrs(n.tip,{d:surface,opacity:.75*envelope});
    attrs(n.glint,{d:gleam,opacity:.9*envelope,transform:'translate(0 1.15)'});
    attrs(n.drop,{d:drop,opacity:radius>.01?1:0});
    attrs(n.shine,{cx:cx-radius*.34,cy:cy-.23*radius,rx:radius*.19,ry:radius*.37});
    // Ballistic droplets, then three small glints rising at different speeds under the meniscus.
    n.splash.forEach((dot,i)=>{
      const q=step(p,.19,.503-i*.034);
      const x=cx+(i===0?-1:1)*half*(.08+q*.87);
      const h=(bottom-top)*(i===0?.52:.435);
      circle(dot,x,bottom-1-h*4*q*(1-q),.99*Math.sin(Math.PI*q));
    });
    n.foam.forEach((dot,i)=>{
      const q=step(p,.265+i*.06,.628+i*.065);
      const x=cx+half*([-.56,.61,-.32][i]+Math.sin(q*5+i)*.048);
      const z=bottom-(bottom-top)*(.08+.89*q);
      const alpha=limit((z-y(x)-.85)*.7);
      circle(dot,x,z,[.98,.8,.53][i]*Math.sin(Math.PI*q),alpha*.87);
    });
  }
}
// Add animated layers only while the user is completing or undoing a task.
const pending=new Map(),painted=new WeakMap();
function liquidLayers(){
  return `<g class="liquid">
    <path class="rim"/><path class="color"/><path class="tip"/><path class="glint"/>
    <path class="drop" fill="var(--inked)"/><ellipse class="shine"/>
    <circle class="splash" fill="var(--inked)"/><circle class="splash" fill="var(--inked)"/>
    <circle class="foam"/><circle class="foam"/><circle class="foam"/>
  </g>`;
}
function snapshot(node){
  const parts={};
  for(const entry of node.querySelectorAll('[class]'))parts[entry.getAttribute('class')]=entry;
  parts.splash=node.querySelectorAll('.splash');
  parts.foam=node.querySelectorAll('.foam');
  return parts;
}
function surfaceFor(button,preview=false){
  if(!painted.has(button)){
    button.innerHTML=bowlGlyph(button.dataset.symbol);
    const mask=button.querySelector('.mask');
    mask.innerHTML=liquidLayers();
    const parts=snapshot(mask);
    parts.outline=button.querySelector('.outline');
    painted.set(button,parts);
    if(!preview){
      button.dataset.title=button.title;
      button.setAttribute('aria-label','Отменить завершение задачи');
      button.title='Отменить завершение задачи';
    }
  }
  return painted.get(button);
}
function clearPreview(button){
  if(!painted.has(button))return;
  button.innerHTML=bowlGlyph(button.dataset.symbol,false);
  const entry=button.closest('[data-id]');
  entry.classList.remove('filling');
  updateExit(entry,0);
  entry.style.removeProperty('--wet');
  entry.style.removeProperty('--strike');
  entry.style.removeProperty('--settle');
  button.removeAttribute('style');
  button.title=button.dataset.title;
  button.setAttribute('aria-label',button.title);
  delete button.dataset.title;
  painted.delete(button);
}
function activeButtons(id){
  return [...root.querySelectorAll(`[data-id="${id}"] .seal[data-do="complete"]`)];
}
function previewCompletion(action){
  const buttons=activeButtons(action.id);
  if(!buttons.length)return;
  const p=action.value;
  drawSeal(buttons,p,false);
  for(const button of buttons)updateExit(button.closest('[data-id]'),action.exit||0);
}
function drawSeal(buttons,p,preview){
  const layers=buttons.map(button=>surfaceFor(button,preview));
  pour(layers,geometry[buttons[0].dataset.symbol],p);
  const tilt=-4*(1-fade(p,.14,.72))+1.85*(fade(p,.56,.73)*(1-fade(p,.73,.975)));
  const scale=1-.036*fade(p,0,.108)*(1-fade(p,.108,.27))+.031*fade(p,.56,.73)*(1-fade(p,.73,.975));
  for(const button of buttons){
    if(!preview){
      const row=button.closest('[data-id]');
      row.classList.add('filling');
      row.style.setProperty('--settle',1-fade(p,.19,.68));
      row.style.setProperty('--strike',round(100*fade(p,.65,.965))+'%');
      button.style.setProperty('--tilt',round(tilt)+'deg');
    }
    button.style.setProperty('--press',scale);

    button.style.setProperty('--draw',1-fade(p,.69,.952));
    button.style.setProperty('--show',fade(p,.663,.735));
  }
}
function stopCompletion(id){
  const action=pending.get(id);
  if(!action)return;
  cancelAnimationFrame(action.frame);
  pending.delete(id);
  for(const button of activeButtons(id))clearPreview(button);
}
export function stopAllCompletions(){
  for(const id of pending.keys())stopCompletion(id);
}
// Departure can be interrupted. Layout is committed once, after the icon has faded.
function updateExit(entry,progress){
  if(!progress&&!entry.classList.contains('retiring'))return;
  entry.classList.toggle('retiring',progress>0);
  entry.style.setProperty('--exit',round(fade(progress,0,1)));
  entry.style.setProperty('--fold',round(fade(progress,.17,.98)));
  const lead=entry.matches('.hero,.tile');
  if(!lead)return;
  const next=entry.parentNode.querySelector('.row');
  next?.classList.toggle('rising',progress>0);
  next?.style.setProperty('--lift',round(fade(progress,.08,1)));
}

export function filling() { return pending.size>0; }
export function toggleCompletion(id, finish, cancelled) {
  const current=pending.get(id);
  if(current){
    current.direction*=-1;
    current.filledAt=null;
    return;
  }
  if(!motionOK()){ finish(id); return; }
  const action={id,value:0,exit:0,direction:1,last:null,filledAt:null};
  pending.set(id,action);
  const step = now => {
    const delta=action.last===null?0:Math.max(0,now-action.last);
    action.last=now;
    if(action.direction<0 && action.exit>0)action.exit=limit(action.exit-delta/175);
    else action.value=limit(action.value+action.direction*delta/820);
    if(action.direction<0 && action.value<=0){stopCompletion(id);cancelled();return}
    if(action.value===1 && action.direction>0){
      if(action.filledAt===null)action.filledAt=now;
      if(now-action.filledAt>=200)action.exit=limit(action.exit+delta/185);
    }
    previewCompletion(action);
    if(action.exit===1 && action.direction>0){
      pending.delete(id);
      finish(id);
    }else action.frame=requestAnimationFrame(step);
  };
  step(performance.now());
}
export function paintPending() {
  for(const action of pending.values())previewCompletion(action);
}
// Read positions together, before starting animations. Include one row just outside each edge.
function visibleRows() {
  const list=root.querySelector('.feed:not([inert])');
  if (!list) return [];
  const bounds=list.getBoundingClientRect(), rows=[];
  for(const entry of list.querySelectorAll('[data-id]')){
    const rect=entry.getBoundingClientRect();
    if (rect.top>bounds.bottom+80) break;
    if (rect.bottom>=bounds.top-80) rows.push({entry,y:rect.top,lead:entry.classList.contains('hero')});
  }
  return rows;
}
export function capture() {
  const rows=new Map(visibleRows().map(({entry,y,lead})=>[entry.dataset.id,{y,lead}]));
  return { rows,scroll:scrollArea()?.scrollTop || 0 };
}
export function settle(before) {
  const list=scrollArea();
  if (!list) return;
  list.scrollTop=before.scroll;
  shade(list);
  if (!motionOK()) return;
  const timing={duration:290,easing:'cubic-bezier(.18,.72,.24,1)'};
  for(const {entry,y:top,lead} of visibleRows()){
    const old=before.rows.get(entry.dataset.id);
    if(lead&&!old?.lead){
      for(const part of entry.querySelectorAll('.task-text,.seal,.vignette'))
        part.animate([{opacity:0,transform:'translateY(12px)'},{opacity:1,transform:'none'}],timing);
    }else if(!old||lead!==old.lead){
      entry.animate([{opacity:0,transform:'translateY(10px)'},{opacity:1,transform:'none'}],timing);
    }else {
      const y=old.y-top;
      if(Math.abs(y)>.5)entry.animate([{transform:`translateY(${y}px)`},{transform:'none'}],timing);
    }
  }
}
