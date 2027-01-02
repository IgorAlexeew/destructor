import { call, on, isWindows } from './platform.js';
import { Workspace } from './workspace.js';
import { draft, locate, saveCommand, iconNames } from './board.js';
import { browseIcons, selectIcon } from './icon-picker.js';
import { preferences, previewPanel, chooseAppearance } from './appearance.js';
import { papers } from './artwork.js';
import { root, paint, confirmDialog, confirmText, renderUndo, sizeField, shade, scrollArea,
  sizeContent, setDestination, switchList, showUpdate, notice } from './view.js';
import { bindDrag, dragging } from './drag.js';
import { capture, settle, paintPending, filling, toggleCompletion, stopAllCompletions } from './completion.js';

const workspace = new Workspace(call);
const dev = {
  kind: isWindows ? 'desktop' : 'android', list: 'main', screen: 'main',
  pinned: false, backdrop: 'fjord', appearance: preferences(), card: null, signedIn: false,
  get board() { return workspace.board; },
  get offline() { return workspace.offline; }
};
let updateVersion = null, installing = false;
let writing = false, reading = null, undoTimer, undoText, hostActive = true;
const modal = () => root.querySelector('dialog[open]');
const editing = () => !!(dev.card || modal());
const errorText = error => {
  if (error.status === 412 || error.status === 404) return 'Список изменился на другом устройстве. Проверь новое положение задачи.';
  if (error.status === 422 || error.status === 400) return 'Проверь название, заметку и положение задачи.';
  if (error.status === 429) return 'Слишком много попыток. Попробуй через минуту.';
  if (error.status === 403) return 'Яндекс подтвердил вход для другого приложения. Повтори вход в Destructor.';
  return 'Не удалось связаться с сервером.';
};
const busy = () => editing() || dragging() || writing || filling() || !!workspace.undo;
function updateAction() {
  const waiting = busy() || dev.signingIn;
  // Do not insert or move a control under a gesture, the editor, or an active undo.
  if (waiting && !root.querySelector('.update')) return;
  showUpdate(updateVersion, installing, waiting);
}
function syncShell() {
  call('hold', { enabled: busy() || dev.signingIn }).catch(()=>{});
  updateAction();
}
async function installUpdate() {
  if (installing || busy() || !updateVersion || dev.signingIn) return;
  installing = true;
  root.inert = true;
  updateAction();
  try {
    await call('installUpdate', { version:updateVersion });
  } catch {
    notice('Не удалось запустить обновление. Повтори попытку позже.');
  } finally {
    installing = false;
    root.inert = false;
    updateAction();
  }
}
function paintCurrent(animate = false, removedId) {
  paint(dev, animate, removedId);
  paintPending();
  if (dev.signedIn && workspace.undo && !dev.card) renderUndo(undoText);
  syncShell();
}
function clearUndo() {
  clearTimeout(undoTimer);
  workspace.undo = null;
  root.querySelector('.snack')?.remove();
  syncShell();
}
function go(list) {
  if (list !== 'history') dev.list = list;
  dev.screen = list;
  dev.card = null;
}
function changeScreen(list) {
  if (dev.screen === list) return;
  const previous = dev.screen;
  go(list);
  if (previous === 'edit' || dev.board.revision === null) return paintCurrent(true);
  switchList(dev, previous);
}
function restoreScroll(y) {
  paintCurrent();
  const el=scrollArea();
  if (el) { el.scrollTop=y; shade(el); }
}
function edit(id, list = dev.list) {
  if (dev.board.revision === null) return notice('Сначала дождись загрузки задач.');
  const card = draft(dev.board,list,id);
  if (!card) return notice('Задачи уже нет в активном списке.');
  clearUndo();
  card.initial = JSON.stringify(saveCommand(card));
  dev.card = card;
  dev.list = card.from;
  dev.screen = 'edit';
  paintCurrent(true);
  if (!id) root.querySelector('.title').focus({preventScroll:true});
}
function expired() {
  modal()?.close('cancel');
  cancelDrag();
  stopAllCompletions();
  clearUndo();
  workspace.load(null);
  dev.signedIn = false;
  dev.signingIn = false;
  go('main');
  paintCurrent();
}
async function refresh(force = false) {
  if (reading) return reading;
  if (!dev.signedIn || installing || writing || dragging() || filling() || (!force && (editing() || !hostActive))) return;
  const previous = dev.board, wasOffline = dev.offline;
  reading = (async()=>{
    try {
      const changed = await workspace.refresh();
      if (changed && !dragging() && !editing() && !filling()) {
        const before=capture();
        paintCurrent(); settle(before);
      }
    } catch (error) {
      if (error.status === 401) { expired(); notice('Сессия истекла. Войди снова.'); }
      else if (dev.signedIn && !editing() && !dragging()) {
        if (dev.offline !== wasOffline) restoreScroll(scrollArea()?.scrollTop || 0);
        if (previous.revision === null || error.status===412) notice(errorText(error));
      }
    } finally { reading = null; }
  })();
  return reading;
}
function announceChange(message) {
  clearTimeout(undoTimer);
  undoText = message;
  if (workspace.undo) undoTimer = setTimeout(clearUndo,5000);
}
function reveal(id) {
  if (!id) return;
  const node=root.querySelector(`[data-id="${id}"]`);
  if (node) {
    node.classList.add('done-flash');
    node.scrollIntoView({block:'nearest'});
  }
}

async function apply(command, revision, message, target, undoing = false) {
  if (writing || !dev.signedIn) return;
  writing = true;
  syncShell();
  const stay = command.action==='complete' || command.action==='reopen';
  const keepDraft = dev.card;
  const scroll = scrollArea()?.scrollTop || 0;
  // List gestures already check writing. Keep scrolling available while the server acknowledges completion.
  if (!stay || undoing) root.querySelector('.surface')?.setAttribute('inert','');
  try {
    if (reading) await reading;
    if (!dev.signedIn) return;
    const saved = await workspace.apply(command, revision, undoing);
    if (!dev.signedIn) return;
    const before = stay ? capture() : null;
    notice('');
    announceChange(message);
    if (!stay || target) go(target || dev.list);
    paintCurrent(!!keepDraft, stay && saved ? command.id : null);
    if (stay) settle(before);
    else reveal(saved ? (command.id || workspace.undo?.id) : null);
    if (workspace.cacheFailed) notice('Сохранено на сервере. Не удалось обновить копию на устройстве.');
  } catch (error) {
    if (error.status === 401) { expired(); notice('Сессия истекла. Войди снова.'); return; }
    if (workspace.uncertain) {
      try { await workspace.refresh(); }
      catch (readError) { if (readError.status===401) { expired();return; } }
    }
    restoreScroll(scroll);
    if (keepDraft && (error.status===412 || error.status===404)) {
      if (!workspace.canUpdate(keepDraft)) {
        keepDraft.id=undefined;
        keepDraft.revision=dev.board.revision;
        paintCurrent();
        notice('Задача больше не активна. Черновик можно добавить как новую задачу.');
      } else {
        const current=locate(dev.board,keepDraft.id)?.item;
        const info=current ? 'Сейчас на сервере «'+current.title+'». Продолжить работу с черновиком, учитывая новую версию?' :
          'Порядок задач изменился. Проверить список перед добавлением задачи?';
        if (await ask('Список изменился',info,'Продолжить')) {
          keepDraft.revision=dev.board.revision;
          notice('Проверь черновик и подтверди действие ещё раз.');
        }
      }
    } else {
      notice(!error.status || error.status>=500 ?
        'Ответ не получен. Проверь список перед повтором.' + (keepDraft?' Черновик остался в редакторе.':'') : errorText(error));
    }
  } finally {
    writing = false;
    root.querySelector('.surface')?.removeAttribute('inert');
    syncShell();
  }
}
async function save() {
  const card = dev.card;
  if (!card?.title.trim()) return;
  if (workspace.uncertain || dev.offline) {
    await refresh(true);
    if (dev.offline || workspace.uncertain) return notice('Нет связи. Черновик остался в редакторе.');
  }
  return apply(saveCommand(card),card.revision,card.id?'Сохранено':'Добавлено',card.to);
}
function move(id,to,index,revision = dev.visibleRevision) {
  if (revision !== dev.board.revision) {
    paintCurrent();
    return notice(errorText({status:412}));
  }
  const old=locate(dev.board,id);
  if (!old || old.list==='history' || (old.list===to && old.index===index)) return;
  return apply({action:'move',id,to,index},revision,
    old.list===to?'Порядок изменён':to==='main'?'Теперь в «Главном»':'Теперь в «Куче»',to);
}
async function undo() {
  const entry=workspace.undo;
  if (!entry) return;
  clearUndo();
  const c=entry.command;
  await apply(c, entry.revision, '', c.action==='reopen' ? null : c.to, true);
}
async function ask(title,detail,action) {
  const answer=confirmDialog(title,detail,action);
  syncShell();
  try { return await answer; } finally { syncShell(); }
}
async function account() {
  if (!dev.signedIn || writing || modal()) return;
  cancelDrag();
  stopAllCompletions();
  if (await ask('Выйти из аккаунта?', 'На этом устройстве исчезнут сохранённые задачи. На сервере они останутся.', 'Выйти')) {
    try { await call('logout');expired(); }
    catch { notice('Не удалось завершить сессию на сервере. Повтори при подключении.'); }
  }
}
async function appearance() {
  if (installing || writing || dragging() || filling() || modal()) return;
  const choice = chooseAppearance(root, dev);
  syncShell();
  const result = await choice;
  syncShell();
  if (dev.signedIn && !dev.card && dev.visibleRevision !== dev.board.revision)
    restoreScroll(scrollArea()?.scrollTop || 0);
  if (result === 'account') await account();
}
function selectList(list) {
  if (dev.card) {
    dev.card.to=list;
    setDestination(root,list);
    root.querySelector('.commit .ink').textContent=confirmText(dev.card);
  } else changeScreen(list);
}
function back() {
  if (installing) return;
  if (modal()) { if (!modal().inert) modal().close('cancel');return; }
  if (dragging()) return cancelDrag();
  if (writing) return;
  if (dev.card || dev.screen==='history') return changeScreen(dev.list);
  if (dev.list==='pile') return changeScreen('main');
  call('hide').catch(()=>{});
}
async function execute(button) {
  const action=button.dataset.do;
  // A refresh may land between a gesture and its animation finishing.
  const revision=dev.visibleRevision;
  const id=button.closest('[data-id]')?.dataset.id;
  if (installing || dragging() || writing || !action || button.disabled) return;
  if (filling() && action!=='complete') stopAllCompletions();
  if (action==='complete' && filling() && !button.closest('.filling')) return;
  switch (action) {
    case 'installUpdate': await installUpdate();break;
    case 'login':
      try { await call('login');dev.signingIn=true;paintCurrent(); }
      catch { notice('Браузер не открылся. Проверь приложение по умолчанию.'); }
      break;
    case 'list': selectList(button.dataset.list);break;
    case 'main': changeScreen('main');break;
    case 'history': changeScreen('history');break;
    case 'edit': edit(id);break;
    case 'new': edit();break;
    case 'cancel': back();break;
    case 'commit': await save();break;
    case 'icons': browseIcons(root,dev.card.art);break;
    case 'choose-art':
      if (!iconNames.includes(button.dataset.art)) return;
      dev.card.art=button.dataset.art;
      selectIcon(root,dev.card.art);
      break;
    case 'complete':
      toggleCompletion(id, taskId=>apply({action:'complete',id:taskId},revision,'Готово'),syncShell);
      syncShell();break;
    case 'restore': await apply({action:'reopen',id},revision,'Возвращено');break;
    case 'undo': await undo();break;
    case 'delete':
      if (await ask('Удалить задачу?',dev.card.title,'Удалить')) {
        clearUndo();
        await apply({action:'delete',id:dev.card.id},dev.card.revision,'',dev.list);
      }
      break;
    case 'online': await refresh(true);break;
    case 'appearance': await appearance();break;
    case 'pin':
      dev.pinned=!dev.pinned;
      await call('pin',{enabled:dev.pinned});
      button.setAttribute('aria-pressed',String(dev.pinned));
      button.title=dev.pinned?'Открепить панель':'Закрепить панель';
      button.setAttribute('aria-label',button.title);
      break;
    case 'close': await call('hide');break;
  }
}

const cancelDrag = bindDrag(dev,()=>!writing&&!filling()&&!editing(),move,restoreScroll,syncShell);
root.addEventListener('click',e=>{
  const button=e.target.closest('button');
  if (button)execute(button).catch(()=>notice('Не удалось выполнить действие.'));
});
root.addEventListener('input',e=>{
  const el=e.target,field=el.dataset.field;
  if (!field || !dev.card) return;
  if (field==='title')el.value=el.value.replace(/[\r\n\u2028\u2029]+/g,' ');
  dev.card[field]=el.value;
  sizeField(el);
  const area=scrollArea();
  if (area) {
    if (el.selectionEnd===el.value.length) {
      const overflow=el.getBoundingClientRect().bottom-area.getBoundingClientRect().bottom+18;
      if (overflow>0) area.scrollTop+=overflow;
    }
    shade(area);
  }
  root.querySelector('.commit').disabled=!dev.card.title.trim();
});
root.addEventListener('scroll',e=>{if(e.target.matches('.feed,.edit-main,.tail'))shade(e.target);},true);
document.addEventListener('keydown',e=>{
  if (installing || e.isComposing || modal()) return;
  if (e.key==='Escape') { e.preventDefault();back();return; }
  if (!dev.signedIn || writing || dragging())return;
  if (dev.card && e.key==='Enter' && (e.ctrlKey || e.target.matches('.title'))) {
    e.preventDefault();save();return;
  }
  if (dev.card || filling()) return;
  const handle=e.target.closest('.handle');
  if (handle && ['ArrowUp','ArrowDown','Home','End'].includes(e.key)) {
    e.preventDefault();
    const id=handle.closest('[data-id]').dataset.id;
    const match=locate(dev.board,id);
    if (!match) return paintCurrent();
    const {list,index}=match;
    const last=dev.board[list].length-1;
    const next={ArrowUp:index-1,ArrowDown:index+1,Home:0,End:last}[e.key];
    Promise.resolve(move(id,list,Math.min(last,Math.max(0,next)))).then(()=>
      root.querySelector(`[data-id="${id}"] .handle`)?.focus({preventScroll:true}));
  } else if (e.target.closest('.route') && ['ArrowLeft','ArrowRight'].includes(e.key)) {
    e.preventDefault();const to=e.key==='ArrowLeft'?'main':'pile';selectList(to);
    root.querySelector(`.destination[data-list="${to}"]`).focus({preventScroll:true});
  } else if(e.code==='KeyN'&&!e.altKey&&!e.ctrlKey&&!e.metaKey) {e.preventDefault();edit();}
});
// The hero is fixed, but wheel gestures anywhere on the list scroll the remaining tasks.
root.addEventListener('wheel',e=>{
  if (e.ctrlKey || !e.target.closest('.feed.anchored') || e.target.closest('.tail')) return;
  const tail=e.target.closest('.feed.anchored').querySelector('.tail');
  if (!tail || tail.scrollHeight <= tail.clientHeight) return;
  e.preventDefault();
  const unit=e.deltaMode===1?22:e.deltaMode===2?tail.clientHeight:1;
  tail.scrollTop+=e.deltaY*unit;
},{passive:false});
// WebView applies Android's text zoom after evaluating CSS size queries.
// Use the rendered font to keep the picker and task rows within the screen.
if (!isWindows) {
  function fitText() {
    const room = innerWidth / parseFloat(getComputedStyle(root).fontSize);
    if (room >= 20) delete root.dataset.large;
    else root.dataset.large = room < 13 ? 'narrow' : 'stacked';
  }
  fitText();
  window.addEventListener('resize', fitText);
}
window.addEventListener('resize',sizeContent);
document.fonts.ready.then(sizeContent);
window.addEventListener('online',()=>refresh());
document.addEventListener('visibilitychange',()=>{if (!document.hidden)refresh();});

async function navigate(route) {
  if (!dev.signedIn || !route || writing) return;
  if (modal()) return;
  if (dev.card && JSON.stringify(saveCommand(dev.card)) !== dev.card.initial &&
      !(await ask('Закрыть черновик?', 'Перейти из виджета без сохранения текущих изменений?', 'Перейти'))) return;
  go('main');
  paintCurrent();
  await refresh(true);
  if (!dev.signedIn) return;
  if (route.action==='new') edit();
  if (route.action==='edit' && route.id) edit(route.id,'main');
}
function initialize(state) {
  dev.signedIn=state.signedIn;
  dev.signingIn=false;
  dev.pinned=!!state.pinned;
  dev.backdrop=Object.hasOwn(papers,state.backdrop)?state.backdrop:'fjord';
  dev.appearance=preferences(state.appearance);
  previewPanel(root,{...dev.appearance,backdrop:dev.backdrop});
  workspace.load(state.signedIn?state.cache:null);
  go('main');
  paintCurrent();
  if (state.route) navigate(state.route);
  else if (state.signedIn) refresh(true);
  if (state.error) notice(state.error);
}
on('update', version=>{
  updateVersion = typeof version==='string' && /^\d+(?:\.\d+){2,3}$/.test(version) ? version : null;
  updateAction();
});
on('signedIn', state=>dev.signedIn ? refresh() : initialize(state));
on('notice',text=>{if (!dev.signedIn){dev.signingIn=false;paintCurrent();}notice(text);});
on('active',active=>{hostActive=active;if (active)refresh();});
on('route',navigate);
on('account',account);
on('appearance',appearance);
on('back',back);
on('expired',expired);
call('init').then(initialize).catch(()=>{
  paintCurrent();
  notice('Не удалось восстановить сессию. Попробуй войти снова.');
});
setInterval(()=>{if(!document.hidden)refresh();},30000);
