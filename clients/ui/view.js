import { labelText, glyph, icon, miniBrand, escapeText, two, heroPrint, drawArt,
  picker, completionButton, northArt, symbolFor, miniature, emblem } from './artwork.js';

export const listNames = { main:'Главное', pile:'Куча', history:'Выполненные' };
export const root = document.getElementById('root');
const mobile = () => root.classList.contains('android');
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

function network(dev) {
  if (!dev.offline) return '';
  const time = dev.board.updated && new Date(dev.board.updated);
  const formatted = time && time.toLocaleTimeString('ru-RU',{hour:'2-digit',minute:'2-digit'});
  return `<aside class="network" role="status"><i class="lamp"></i>${labelText('Нет сети')}
    <time>${formatted ? labelText('Обновлено в') + '<span class="digits">' + formatted + '</span>' : ''}</time>
    ${glyph('online','retry','Повторить подключение','retry')}</aside>`;
}

function taskCopy(item,showNote=true){
  return `<strong class="task-name">${escapeText(item.title)}</strong>${item.note&&showNote?`<span class="task-note">${escapeText(item.note)}</span>`:''}`;
}

function blank(list){
  return `<div class="blank">${miniBrand}${{main:'Всё главное сделано',pile:'В «Куче» пока пусто',history:'Нет выполненных задач'}[list]}</div>`;
}
function destination(dev){
  const board=dev.board;
  const active=dev.card?.to||dev.list;
  const cell=(key,scene)=>{
    const face=`<span class="route-title"><span class="label ink">${listNames[key]}</span><span class="amount digits">${two(board[key].length)}</span></span>
      ${drawArt(scene)}`;
    return `<button class="destination" data-do="list" data-list="${key}" aria-pressed="${active===key}">
      ${face}<span class="daylight" aria-hidden="true">${face}</span>
      <i class="select-mark">${icon('check')}</i><span class="landing">${icon('last')}${labelText('В конец')}</span></button>`;
  };
  return `<div class="route split" role="group" aria-label="${dev.card?'Список задачи':'Открыть список'}" data-to="${active}">
    ${cell('main','summit')}${cell('pile','cairn')}</div>`;
}
export function setDestination(root,list){
  const route=root.querySelector('.route');
  route.dataset.to=list;
  for(const button of route.querySelectorAll('.destination')){
    button.setAttribute('aria-pressed',String(button.dataset.list===list));
  }
}

function row(item,index,list){
  const first=list==='main'&&index===0,done=list==='history';
  const handle=glyph('handle','grip','Перетащить «'+item.title+'». Клавиши ↑ и ↓ меняют место.','handle','aria-keyshortcuts="ArrowUp ArrowDown Home End"');
  const attrs=`data-id="${item.id}" data-list="${list}"`;
  if(first)return `<article class="hero" ${attrs}>${heroPrint()}
    <div class="kicker">${miniBrand}<i></i><span class="caps">Сейчас</span></div>${handle}
    <button class="task-text" data-do="edit" title="Открыть задачу">${taskCopy(item)}</button>
    ${completionButton(item)}</article>`;
  if(done)return `<article class="row" ${attrs}>${completionButton(item,true)}
    <div class="copy-part">${taskCopy(item,false)}</div></article>`;
  const text=`<button class="copy-part" data-do="edit" title="Открыть задачу">
    <span class="words">${taskCopy(item,list==='pile')}</span></button>`;
  return `<article class="row" ${attrs}>${completionButton(item)}${text}${handle}</article>`;
}
function highlight(item,index,list){
  const number=two(index+1);
  if(list==='main'&&index===0){
    const symbol=symbolFor(item);
    return `<div class="ghost lead hero" aria-hidden="true">
      ${heroPrint()}<i class="drop-line"></i>
      <div class="kicker"><span class="num digits">${number}</span><i></i><span class="caps">Сейчас</span></div>
      ${icon('grip','grip')}
      <div class="task-text"><b class="task-name">${escapeText(item.title)}</b>${item.note?`<span class="task-note">${escapeText(item.note)}</span>`:''}</div>
      <span class="seal" data-symbol="${symbol}">${emblem(symbol,'bowl')}</span>
    </div>`;
  }
  const note=item.note?`<span class="description">${escapeText(item.note)}</span>`:'';
  return `<div class="ghost" aria-hidden="true">
    <i class="drop-line"></i><span class="num digits">${number}</span>${miniature(item.art)}
    <div class="copy-ghost"><b>${escapeText(item.title)}</b>${note}</div>${icon('grip','grip')}</div>`;
}

export function listBody(board, list, items = board[list], moving = null) {
  const current = board.main.find(item => item.id !== moving?.id);
  const reminder = list === 'pile' && current ? `<button class="remind" data-do="main"><span class="remind-title">${miniBrand}${labelText('Сейчас')}</span>
    <b>${escapeText(current.title)}</b>${icon('right')}</button>` : '';
  const heading = list === 'history' ? '<h2>Выполненные</h2>' : '';
  const rows = items.map((item, i) => item === moving ? highlight(item, i, list) : row(item, i, list));
  if (list === 'main' && rows.length > 1) {
    return `${rows.shift()}<h2>Дальше</h2><div class="tail">${rows.join('')}</div>`;
  }
  return reminder + heading + (rows.join('') || blank(list));
}
const shortList = 18;
export function feed(dev, list = dev.screen, inactive = false) {
  if (dev.board.revision === null) return `<div class="feed"><div class="blank">${miniBrand}${dev.offline?'Нет сохранённых задач':'Загрузка…'}</div></div>`;
  return `<div class="feed ${list==='main'?'primary':list}${dev.board[list].length>shortList?' long':''}" ${inactive?'inert ':''}data-screen="${list}" aria-label="${listNames[list]}">${listBody(dev.board,list)}</div>`;
}

function pages(dev) {
  // Mount a short adjacent list once, avoiding a forced layout on the first tap.
  const other = dev.list === 'main' ? 'pile' : 'main';
  const adjacent = dev.screen !== 'history' && dev.board.revision !== null && dev.board[other].length <= shortList
    ? feed(dev,other,true) : '';
  return `<div class="viewport"><div class="pages" data-active="${dev.screen}">${feed(dev)}${adjacent}</div></div>`;
}

// A board repaint discards this cache. While its revision is current, each
// visited list keeps its own scroll container, layout and already decoded SVGs.
export function finishSlide() {
  for (const list of root.querySelectorAll('.pages > .feed')) {
    if (list.inert) list.remove();
    else for (const motion of list.getAnimations()) motion.finish();
  }
}

function addPage(track, dev, screen) {
  const page = document.createElement('template');
  page.innerHTML = feed(dev, screen);
  const list = page.content.firstElementChild;
  list.inert = true;
  track.append(list);
  // Commit the starting style once so the first visit also transitions.
  list.getBoundingClientRect();
  return list;
}

export function switchList(dev, previous) {
  const track = root.querySelector('.pages');
  const current = track.querySelector('.feed:not([inert])');
  const incoming = track.querySelector(`[data-screen="${dev.screen}"]`) || addPage(track, dev, dev.screen);
  current.classList.remove('arrive');
  current.inert = true;
  incoming.inert = false;
  track.dataset.active = dev.screen;
  setDestination(root, dev.list);
  if (previous === 'history' || dev.screen === 'history') {
    const button = root.querySelector('.old');
    const {action, label} = historyAction(dev);
    button.dataset.do = action;
    button.innerHTML = label;
    const add = root.querySelector('.footer .add');
    if (add) add.hidden = dev.screen === 'history';
    if (!reducedMotion.matches) {
      button.animate([{opacity:.55,transform:'translateX(-4px)'},{opacity:1,transform:'none'}],
        {duration:185,easing:'ease-out'});
    }
  }
  sizeContent();
}

function historyAction(dev) {
  return dev.screen === 'history'
    ? { action:'cancel', label:icon('back') + labelText('К списку') }
    : { action:'history', label:icon('history') + labelText('Выполненные') };
}

function historyButton(dev) {
  const {action, label} = historyAction(dev);
  return `<button class="old" data-do="${action}">${label}</button>`;
}

function footer(dev){
  const desktop=dev.kind==='desktop', pinned=dev.pinned;
  const system=desktop?glyph('pin','pin',pinned?'Открепить панель':'Закрепить панель','icon',`aria-pressed="${pinned}"`)+glyph('close','close','Закрыть панель'):'';
  const settings=desktop?glyph('appearance','picture','Оформление панели','icon appearance-button','aria-haspopup="dialog"'):'';
  const add=glyph('new','plus','Добавить задачу','icon add',dev.screen==='history'?'hidden':'');
  return `<footer class="footer">${historyButton(dev)}${settings}<div class="actions">${add}${system}</div></footer>`;
}
export function confirmText(card){
  return !card.id?'Добавить':card.to!==card.from?'Перенести':'Сохранить';
}

function editSheet(card) {
  return `<section class="sheet editor" aria-label="Карточка задачи">
    <div class="edit-main"><div class="edit-fields">
      <textarea class="title" rows="1" autocomplete="off" data-field="title" aria-label="Название" maxlength="200" placeholder="Что сделать?">${escapeText(card.title)}</textarea>
      <textarea class="detail-note" rows="1" data-field="note" aria-label="Заметка" maxlength="8000" placeholder="Добавить заметку">${escapeText(card.note)}</textarea>
    </div>${picker(card)}
    ${card.id?'<button data-do="delete" class="erase">Удалить задачу</button>':''}</div>
    <div class="confirm"><button class="minor" data-do="cancel">${labelText('Отмена')}</button>
      <button class="commit" data-do="commit" ${card.title.trim()?'':'disabled'}>${labelText(confirmText(card))}${icon('check')}</button></div>
  </section>`;
}

function mobileHeader(dev){
  return `<header class="mobile-head">${historyButton(dev)}
    <button class="paper-choice" data-do="appearance" aria-haspopup="dialog">${icon('picture')}${labelText('Оформление')}</button>
  </header>`;
}
function mobileContent(dev){
  const add=dev.card?'':glyph('new','plus','Добавить задачу','icon add');
  return `<div class="mobile-view">${network(dev)}<div class="space">
    <div class="sky-shade" aria-hidden="true"></div>
    ${dev.card?editSheet(dev.card):mobileHeader(dev)+pages(dev)}
    <footer class="mobile-dock">${destination(dev)}${add}</footer>
  </div></div>`;
}

function panel(dev) {
  return `<div class="panel surface">${network(dev)}<div class="space">${destination(dev)}
    ${dev.card?editSheet(dev.card):pages(dev)+footer(dev)}</div></div>`;
}

function signIn(dev) {
  const status = dev.signingIn ? 'Заверши вход в браузере и вернись в приложение.' : 'Войди через Яндекс, чтобы видеть свои задачи на всех устройствах.';
  return `<div class="glass welcome">${northArt(dev.backdrop)}
    <div class="welcome-copy">
      ${miniBrand}<h1>Destructor</h1><p role="status">${status}</p>
      <button class="login" data-do="login">${dev.signingIn?'Начать заново':'Войти через Яндекс'}${icon('right')}</button>
    </div>
    ${mobile()?'':glyph('close','close','Скрыть панель')}</div>`;
}

// A confirmed completion only changes one task. Keep the remaining rows in their
// current scroll container so the closing gap can animate without rebuilding the list.
function removeTask(dev, id) {
  const page = root.querySelector('.feed:not([inert])');
  const removed = page?.querySelector(`[data-id="${id}"]`);
  const items = dev.board[dev.screen];
  if (!removed || !items?.length || root.querySelector('.network') || items.some(item=>item.id===id)) return false;
  finishSlide();
  if (removed.matches('.hero')) {
    page.querySelector('.row').remove();
    removed.outerHTML = row(items[0],0,'main');
  } else removed.remove();
  if (dev.screen === 'main' && items.length === 1) {
    page.querySelector('.tail').remove();
    page.querySelector('h2').remove();
  }
  for (const count of root.querySelectorAll('.route .amount')) {
    count.textContent = two(dev.board[count.closest('.destination').dataset.list].length);
  }
  root.querySelector('.snack')?.remove();
  return true;
}

export function paint(dev, animate = false, removedId) {
  dev.visibleRevision = dev.board.revision;
  if (!dev.signedIn) notice('');
  root.className = 'scene ' + dev.kind;
  if (removedId && removeTask(dev,removedId)) return sizeContent();
  if (!dev.signedIn) root.innerHTML = signIn(dev);
  else if (!mobile()) root.innerHTML = panel(dev);
  else {
    // Preserve the landscape and its painted layer across edits and board refreshes.
    const surface = root.querySelector('.glass > .surface');
    if (surface) surface.innerHTML = mobileContent(dev);
    else root.innerHTML = `<div class="glass">${northArt(dev.backdrop)}<div class="surface">${mobileContent(dev)}</div></div>`;
  }
  if (animate) root.querySelector('.sheet,.feed')?.classList.add('arrive');
  sizeContent();
}
// Insert independently of paint() so a completed download never replaces the list or draft.
export function showUpdate(version, installing, disabled) {
  const parent = root.querySelector('.welcome-copy,.mobile-view,.panel');
  if (!parent) return;
  let button = parent.querySelector('.update');
  if (!version) {
    if (button) { button.remove();sizeContent(); }
    return;
  }
  if (!button) {
    button = document.createElement('button');
    button.type = 'button';
    button.className = 'update';
    button.dataset.do = 'installUpdate';
    button.innerHTML = icon('update') + '<span class="digits"></span><span class="ink"></span>';
    if (parent.matches('.welcome-copy')) parent.append(button);
    else parent.prepend(button);
    sizeContent();
  }
  button.querySelector('.digits').textContent = version;
  button.querySelector('.ink').textContent = installing ? 'Подготовка…'
    : mobile() ? 'Установить обновление' : 'Обновить и перезапустить';
  button.disabled = disabled || installing;
}

export function sizeContent() {
  root.querySelectorAll('textarea').forEach(sizeField);
  const list = root.querySelector('.feed.primary:not([inert])');
  const lead = list?.querySelector('.hero');
  if (lead && !mobile()) list.classList.toggle('anchored',list.clientHeight >= lead.offsetHeight + 124);
  const scroller = scrollArea();
  // Share the remaining space between complete rows, including a drag placeholder.
  // Two-line titles can still grow, and very short panels keep normal hit targets.
  if (scroller?.matches('.tail')) {
    const height = scroller.clientHeight;
    const slots = Math.floor(height / 56);
    const step = slots > 1 && scroller.childElementCount > slots ? height / slots : 58;
    scroller.style.setProperty('--row-step', step + 'px');
  }
  if (scroller) shade(scroller);
}
export function scrollArea() {
  return root.querySelector('.feed.anchored:not([inert]) .tail') || root.querySelector('.feed:not([inert]),.edit-main');
}
export function shade(el) {
  if (el.closest('.feed[inert]')) return;
  const top = el.scrollTop;
  const more = el.scrollHeight - el.clientHeight - top > 1;
  if (mobile()) {
    const sky = el.closest('.space')?.querySelector('.sky-shade');
    if (sky) sky.style.opacity = Math.min(1, Math.max(0,top)/75);
  }
  el.classList.toggle('scrolled',top > 1);
  el.classList.toggle('more',more);
}

export function sizeField(field){
  field.style.height='auto';
  field.style.height=(field.scrollHeight+2)+'px';
}

export function renderUndo(message) {
  const status=document.createElement('div');
  status.className='snack';
  status.setAttribute('role','status');
  status.innerHTML=`${labelText(message)}<button data-do="undo">${icon('restore')}${labelText('Отменить')}</button>`;
  if (mobile()) root.querySelector('.space')?.append(status);
  else root.querySelector('.footer .old')?.after(status);
}

let noticeTimer;
export function notice(text) {
  const el=document.getElementById('notice');
  clearTimeout(noticeTimer);
  const message = root.querySelector('.welcome-copy p');
  el.hidden = !text || !!message;
  el.textContent = el.hidden ? '' : text;
  if (text && message) message.textContent = text;
  if (!el.hidden) noticeTimer=setTimeout(()=>{el.hidden=true;},5000);
}

export function confirmDialog(title, detail, action) {
  const dialog=document.createElement('dialog');
  dialog.innerHTML=`<h2>${escapeText(title)}</h2><p>${escapeText(detail)}</p>
     <form method="dialog"><button value="cancel" autofocus>Отмена</button>
     <button value="yes">${escapeText(action)}</button></form>`;
  root.append(dialog);
  dialog.showModal();
  return new Promise(resolve=>dialog.onclose=()=>{
    dialog.remove();
    resolve(dialog.returnValue==='yes');
  });
}
