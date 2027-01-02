import { root, feed, listBody, setDestination, listNames, scrollArea, sizeContent, shade, finishSlide } from './view.js';
import { escapeText, miniature } from './artwork.js';

let drag;
export const dragging = () => !!drag;
export function bindDrag(dev, canMove, move, restore, syncShell) {
  function beginDrag(e) {
    const handle=e.target.closest('.handle');
    if (!handle || !canMove() || e.button!==0 || drag || !e.isPrimary) return;
    finishSlide();
    const item=handle.closest('[data-id]'),id=item.dataset.id;
    const from=item.dataset.list,task=dev.board[from].find(t=>t.id===id);
    const area=handle.closest('.space');
    drag={dev,area,handle,id,from,task,revision:dev.visibleRevision,pointer:e.pointerId,x:e.clientX,y:e.clientY,
      scroll:scrollArea().scrollTop,shown:from,active:false};
    syncShell();
  }
  function finish(e) {
    const d=drag;
    if (!d || e.pointerId!==d.pointer) return;
    drag=null;
    syncShell();
    if (!d.active) return;
    if(e.type==='pointerup'){
      d.x=e.clientX;d.y=e.clientY;positionDrag(d);
    }
    cancelHover(d);
    if(d.tick)cancelAnimationFrame(d.tick);
    document.body.classList.remove('dragging');
    if(d.area.hasPointerCapture(d.pointer))d.area.releasePointerCapture(d.pointer);
    const target=e.type==='pointerup'?d.target:null;
    restore(d.scroll);
    if(target)move(d.id,target.to,target.index,d.revision);
  }
  const abort=()=>{if(drag)finish({pointerId:drag.pointer,type:'pointercancel'})};
  root.addEventListener('pointerdown',beginDrag);
  document.addEventListener('pointermove',followDrag);
  document.addEventListener('pointerup',finish);
  document.addEventListener('pointercancel',finish);
  root.addEventListener('lostpointercapture',event=>{if(drag && event.target===drag.area)abort()});
  window.addEventListener('blur',abort);
  return abort;
}

function measureSlots(d) {
  const list=d.area.querySelector('.feed'),scroll=scrollArea();
  const top=list.getBoundingClientRect().top;
  const same=d.from===d.shown;
  d.stops=[...list.querySelectorAll('[data-id]')].map(row=>{
    const rect=row.getBoundingClientRect();
    const fixed=scroll!==list && row.matches('.hero');
    return {fixed,limit:rect.top-top+(fixed?0:scroll.scrollTop)+rect.height*(same||row.matches('.hero')?1:.5)};
  });
  d.slot=null;
  list.querySelector(`[data-id="${d.id}"]`)?.classList.add('origin');
  const height=list.querySelector('.hero')?.getBoundingClientRect().height;
  if(height)list.style.setProperty('--first-height',height+'px');
}

function activateDrag(d){
  d.active=true;
  const area=d.area;
  area.setPointerCapture(d.pointer);
  document.body.classList.add('dragging');
  area.classList.add('sorting');
  area.querySelector('.snack')?.remove();
  const mobile=d.dev.kind==='android';
  area.querySelector(mobile?'.mobile-head':'.footer').hidden=true;
  d.tip=document.createElement('div');
  d.tip.className='drag-tip';d.tip.setAttribute('role','status');
  if(mobile)area.prepend(d.tip);
  else area.append(d.tip);
  measureSlots(d);
}
function followDrag(e){
  const d=drag;
  if(!d||d.pointer!==e.pointerId)return;
  if(!d.active){
    if(Math.hypot(e.clientX-d.x,e.clientY-d.y)<6)return;
    activateDrag(d);
  }
  d.x=e.clientX;d.y=e.clientY;
  positionDrag(d);
}
function cancelHover(d){
  clearTimeout(d.timer);
  d.tab?.classList.remove('over');
  d.tab=null;
}
function enterDestination(d,tab){
  if(d.tab===tab)return;
  cancelHover(d);
  d.tab=tab;
  tab.classList.add('over');
  const next=tab.dataset.list;
  if(d.shown===next)return;
  d.timer=setTimeout(()=>{
    if(drag!==d||d.tab!==tab)return;
    d.shown=next;
    const previous=d.area.querySelector('.feed');
    previous.outerHTML=feed(d.dev,next);
    sizeContent();
    measureSlots(d);
    if(next===d.from)scrollArea().scrollTop=d.scroll;
    setDestination(d.area,next);
    positionDrag(d);
  },370);
}

function previewSlot(d,list,index) {
  if(d.slot===index)return;
  d.slot=index;
  const scroll=scrollArea().scrollTop;
  const board=d.dev.board;
  if(index===null){
    list.innerHTML=listBody(board,d.shown);
    list.querySelector(`[data-id="${d.id}"]`)?.classList.add('origin');
  } else {
    const preview=board[d.shown].filter(item=>item.id!==d.id);
    preview.splice(index,0,d.task);
    list.innerHTML=listBody(board,d.shown,preview,d.task);
  }
  sizeContent();
  scrollArea().scrollTop=scroll;
  shade(scrollArea());
}

function locateDrop(d,list,frame){
  const scroll=scrollArea();
  const offset=d.y-frame.top;
  if (list!==scroll && d.y<scroll.getBoundingClientRect().top && d.stops[0]?.fixed) return 0;
  const index=d.stops.findIndex(stop=>offset+(stop.fixed?0:scroll.scrollTop)<stop.limit);
  return index<0?d.stops.length-(d.shown===d.from?1:0):index;
}

function scrollAtEdge(d,list,frame){
  // Passing the edge on the way back from the bottom dock must not scroll the list.
  const step=d.y<frame.top+24?-1:d.y>frame.bottom-24?1:0;
  const now=performance.now();
  if(step!==d.edge){
    d.edge=step;
    d.repeatAt=now+165;
  }
  if(!step||d.tick)return;
  if(now>=d.repeatAt){
    const previous=list.scrollTop;
    list.scrollTop+=step*Math.min(15,Math.max(4,(now-d.repeatAt)*.42));
    if(previous===list.scrollTop)return;
    d.repeatAt=now;
  }
  d.tick=requestAnimationFrame(()=>{
    d.tick=null;
    if(drag===d)positionDrag(d);
  });
}
function positionDrag(d){
  const list=d.area.querySelector('.feed'),frame=list.getBoundingClientRect();
  const tab=[...d.area.querySelectorAll('.destination')].find(button=>{
    const rect=button.getBoundingClientRect();
    return d.x>=rect.left&&d.x<=rect.right&&d.y>=rect.top&&d.y<=rect.bottom;
  });
  const inside=d.x>=frame.left&&d.x<=frame.right&&d.y>=frame.top-4&&d.y<=frame.bottom;
  let message='Отпустите, чтобы отменить',target=null,slot=null;
  if(tab){
    enterDestination(d,tab);
    const to=tab.dataset.list;
    target={to,index:d.dev.board[to].length-(to===d.from?1:0)};
    message=d.shown===to?'Выберите место или отпустите здесь':'Задержите, чтобы открыть список';
  }else{
    cancelHover(d);
    if(inside){
      slot=locateDrop(d,list,frame);
      target={to:d.shown,index:slot};
      message=listNames[d.shown]+' · место '+(slot+1);
    }
  }
  d.target=target;
  previewSlot(d,list,slot);
  const caption=slot!==null?message:`<span class="held">${miniature(d.task.art)}<span><b>${escapeText(d.task.title)}</b><small>${message}</small></span></span>`;
  if(d.caption!==caption){d.tip.innerHTML=caption;d.caption=caption}
  const scroll=scrollArea(),clip=scroll.getBoundingClientRect();
  if(inside && d.y>=clip.top-4)scrollAtEdge(d,scroll,clip);
  else d.edge=0;
}
