import { call, on, isWindows } from './platform.js';
import { bindWidgetPreview, widgetPreview } from './widget-preview.js';
import { icon, labelText, papers, northArt } from './artwork.js';

const themes = { night:'Ночь', frost:'Иней', pine:'Хвоя' };
const limit = isWindows ? 34 : 22;

export function preferences(value) {
  const level = value?.transparency;
  return {
    theme:Object.hasOwn(themes, value?.theme) ? value.theme : 'night',
    transparent:value?.transparent === true,
    transparency:Number.isInteger(level) && level > 0 && level <= limit ? level : isWindows ? 30 : 16
  };
}

function tint(node, appearance) {
  const amount = appearance.transparent ? appearance.transparency : 0;
  node.style.setProperty('--opacity', (100 - amount) / 100);
}

export function previewPanel(root, appearance, native = true) {
  if (!isWindows) return;
  root.dataset.theme = appearance.theme;
  tint(root, appearance);
  if (native) call('previewAppearance', appearance).catch(() => setGlassAvailable(false));
}

function setGlassAvailable(available) {
  document.documentElement.dataset.glass = available ? 'on' : 'off';
}
on('glassAvailable', setGlassAvailable);

function themeChoice([key, name], draft) {
  const input = `<input type="radio" name="theme" value="${key}" ${key === draft.theme ? 'checked' : ''}>`;
  if (!isWindows) return `<label class="theme-option">
    ${input}<span class="theme-dot" data-theme="${key}">${icon('check')}</span>${labelText(name)}</label>`;
  return `<label class="theme-option">
    ${input}
    <span class="theme-sample" aria-hidden="true">${northArt(draft.backdrop, true)}
      <span data-theme="${key}" class="mini-panel">
        <svg viewBox="0 0 96 58">
          <rect x="7" y="6" width="82" height="25" rx="6" fill="var(--paper)"/>
          <circle cx="76" cy="18.5" r="6.5" fill="var(--accent)"/>
          <path d="M15 16h31m-31 6h19" stroke="var(--ink)" stroke-width="3.3"/>
          <path d="M10 40h2m8 0h44M10 49h2m8 0h30" stroke="var(--fg)" stroke-width="3"/>
        </svg>
      </span>
    </span>
    <span class="theme-label">${icon('check') + labelText(name)}</span>
  </label>`;
}

function wallpapers(draft) {
  const choice = ([key, label]) => `<button type="button" data-paper="${key}" aria-pressed="${draft.backdrop === key}">
    <span class="sample">${northArt(key,true)}<i>${icon('check')}</i></span>${labelText(label)}</button>`;
  return `<h3>Фон приложения</h3><div class="choices">${Object.entries(papers).map(choice).join('')}</div>`;
}

function controls(draft) {
  return `<header><h2 id="appearance-title">${isWindows ? 'Оформление панели' : 'Оформление'}</h2>
      <button type="button" data-dismiss aria-label="Закрыть без изменений">${icon('close')}</button></header>
    <div class="settings">
      ${isWindows ? '' : widgetPreview(draft.backdrop)}
      <fieldset class="themes">
        <legend>${isWindows ? 'Тема' : 'Тема виджета'}</legend>
        <div class="theme-options">${Object.entries(themes).map(item=>themeChoice(item,draft)).join('')}</div>
      </fieldset>
      <label class="glass-toggle">${labelText(isWindows ? 'Прозрачность' : 'Прозрачность виджета')}
        <input type="checkbox" role="switch" name="transparent" ${draft.transparent ? 'checked' : ''}>
      </label>
      <div class="level">
        <input type="range" min="1" max="${limit}" value="${draft.transparency}" name="transparency" aria-label="Уровень прозрачности">
        <output></output>
      </div>
      ${isWindows ? `<p class="unavailable">Сейчас фон останется непрозрачным. Для эффекта нужна Windows 11 версии 22H2 или новее с включённой прозрачностью.</p>` :
        `${wallpapers(draft)}
         <button type="button" class="auto-permission" hidden>
           <span>${icon('update') + labelText('Автообновление')}</span><span class="permission-state"></span>
         </button>
         <button type="button" class="account" data-account>${icon('account') + labelText('Учётная запись')}</button>`}
      <p role="alert" hidden>Не удалось сохранить оформление. Попробуй ещё раз.</p>
    </div>
    <div class="confirm">
      <button type="button" data-dismiss class="minor">${labelText('Отмена')}</button>
      <button type="button" data-save class="commit">${labelText('Готово') + icon('check')}</button>
    </div>`;
}

function bindUpdatePermission(dialog) {
  const button = dialog.querySelector('.auto-permission');
  const status = button.querySelector('.permission-state');
  async function refresh(open = false) {
    try {
      const allowed = await call('updatePermission', {open});
      if (typeof allowed !== 'boolean') return;
      button.hidden = false;
      status.textContent = allowed ? 'Включено' : 'Разрешить';
    } catch {
      status.textContent = 'Недоступно';
    }
  }
  button.onclick = () => refresh(true);
  const unsubscribe = on('active', active => { if (active && dialog.open) refresh(); });
  dialog.addEventListener('close', unsubscribe, {once:true});
  refresh();
}

// Keep the original DOM in place so cancelling preserves scroll, unsaved text and undo.
export function chooseAppearance(root, dev) {
  const dialog = document.createElement('dialog');
  const draft = { ...dev.appearance, backdrop:dev.backdrop };
  dialog.className = 'appearance';
  dialog.setAttribute('aria-labelledby', 'appearance-title');
  dialog.innerHTML = controls(draft);
  const level = dialog.querySelector('.level');
  const slider = level.querySelector('input');
  const warning = dialog.querySelector('[role=alert]');
  const scenery = root.querySelector('.scenery use');

  function updateLevel() {
    slider.disabled = !draft.transparent;
    slider.setAttribute('aria-valuetext', draft.transparency + '%');
    slider.style.setProperty('--fill', (draft.transparency - 1) * 100 / (limit - 1) + '%');
    level.querySelector('output').value = draft.transparent ? draft.transparency + '%' : 'Выкл.';
    tint(dialog, draft);
  }

  function changePaper(key) {
    if (!Object.hasOwn(papers, key)) return;
    draft.backdrop = key;
    scenery?.setAttribute('href', '#bg-' + key);
    for (const use of dialog.querySelectorAll('.theme-sample use,.widget-preview .swatch use')) use.setAttribute('href', '#bg-' + key);
    for (const button of dialog.querySelectorAll('[data-paper]'))
      button.setAttribute('aria-pressed', String(button.dataset.paper === key));
  }

  dialog.oninput = ({target}) => {
    if (target.name === 'theme') draft.theme = target.value;
    if (target.name === 'transparent') draft.transparent = target.checked;
    if (target === slider) draft.transparency = slider.valueAsNumber;
    updateLevel();
    previewPanel(root, draft, target !== slider);
  };

  dialog.oncancel = event => { if (dialog.inert) event.preventDefault(); };
  dialog.onclick = async event => {
    if (dialog.inert) return;
    const button = event.target.closest('button');
    if (!button) {
      if (event.target === dialog && event.clientY < dialog.getBoundingClientRect().top) dialog.close();
      return;
    }
    if (button.hasAttribute('data-dismiss')) return dialog.close();
    if (button.hasAttribute('data-account')) return dialog.close('account');
    if (button.dataset.paper) return changePaper(button.dataset.paper);
    if (!button.hasAttribute('data-save')) return;
    warning.hidden = true;
    dialog.inert = true;
    try {
      await call('appearance', isWindows ? preferences(draft) : draft);
      dev.appearance = preferences(draft);
      dev.backdrop = draft.backdrop;
      dialog.close('saved');
    } catch {
      dialog.inert = false;
      warning.hidden = false;
      warning.scrollIntoView({block:'nearest'});
      button.focus();
    }
  };

  updateLevel();
  root.append(dialog);
  dialog.showModal();
  if (!isWindows) {
    bindWidgetPreview(dialog, dev, draft);
    bindUpdatePermission(dialog);
  }
  if (isWindows) dialog.querySelector('input:checked').focus({ preventScroll:true });
  return new Promise(resolve => {
    dialog.onclose = () => {
      dialog.remove();
      if (dialog.returnValue !== 'saved') {
        previewPanel(root, dev.appearance);
        scenery?.setAttribute('href', '#bg-' + dev.backdrop);
      }
      resolve(dialog.returnValue);
    };
  });
}
