import { call, on, isWindows } from './platform.js';
import { bindWidgetPreview, widgetPreview } from './widget-preview.js';
import { icon, labelText, papers, northArt } from './artwork.js';
import { palettes } from './palettes.js';
import { shade } from './view.js';

const { themes, accents } = palettes;
const modes = { dark:'Тёмный', light:'Светлый' };
const limit = isWindows ? 34 : 22;

export function preferences(value) {
  const level = value?.transparency;
  const theme = Object.hasOwn(themes, value?.theme) ? value.theme : 'night';
  return {
    theme,
    mode:Object.hasOwn(modes, value?.mode) ? value.mode : theme === 'frost' ? 'light' : 'dark',
    accent:Object.hasOwn(accents, value?.accent) ? value.accent : 'orange',
    transparent:value?.transparent === true,
    transparency:Number.isInteger(level) && level > 0 && level <= limit ? level : isWindows ? 30 : 16
  };
}

function tint(node, appearance) {
  const amount = appearance.transparent ? appearance.transparency : 0;
  node.style.setProperty('--opacity', (100 - amount) / 100);
}

function paintTheme(node, theme, mode) {
  node.dataset.theme = theme;
  node.dataset.mode = mode;
  for (const [name,color] of Object.entries(themes[theme][mode]))
    node.style.setProperty('--' + name, color);
}

export function previewPanel(root, appearance, native = true) {
  if (root.dataset.accent !== appearance.accent) {
    root.dataset.accent = appearance.accent;
    const {bright, deep, sun} = accents[appearance.accent];
    root.style.setProperty('--accent', bright);
    root.style.setProperty('--deep', deep);
    root.style.setProperty('--sunlit', sun);
  }
  if (!isWindows) {
    if (appearance.backdrop) root.dataset.backdrop = appearance.backdrop;
    return;
  }
  if (root.dataset.theme !== appearance.theme || root.dataset.mode !== appearance.mode)
    paintTheme(root, appearance.theme, appearance.mode);
  tint(root, appearance);
  if (native) call('previewAppearance', appearance).catch(() => setGlassAvailable(false));
}

function setGlassAvailable(available) {
  document.documentElement.dataset.glass = available ? 'on' : 'off';
}
on('glassAvailable', setGlassAvailable);

function themePicker(draft) {
  const mode = ([key, name]) => `<label class="mode-option">
    <input type="radio" name="mode" value="${key}" ${key === draft.mode ? 'checked' : ''}>
    ${icon(key) + labelText(name)}
  </label>`;
  const choice = ([key, {name}]) => `<label class="theme-option">
    <input type="radio" name="theme" value="${key}" ${key === draft.theme ? 'checked' : ''}>
    <span class="theme-dot" aria-hidden="true" data-theme="${key}">${icon('check')}</span>
    ${labelText(name)}
  </label>`;
  return `<fieldset class="themes">
    <legend>${isWindows ? 'Тема панели' : 'Тема виджета'}</legend>
    <div class="mode-options" role="radiogroup" aria-label="Режим">
      ${Object.entries(modes).map(mode).join('')}
    </div>
    <div class="theme-options" role="radiogroup" aria-label="Палитра">
      ${Object.entries(themes).map(choice).join('')}
    </div>
  </fieldset>`;
}

function accentPicker(draft) {
  const choice = ([key, {name, bright}]) => `<label class="accent-option" style="--swatch:${bright}" title="${name}">
      <input type="radio" name="accent" value="${key}" aria-label="${name}" ${key === draft.accent ? 'checked' : ''}>
      <span>${icon('check')}</span>
    </label>`;
  return `<div class="accent-heading"><h3>Акцент</h3><span data-accent-name>${accents[draft.accent].name}</span></div>
    <div class="accent-options" role="radiogroup" aria-label="Цвет акцента">
      ${Object.entries(accents).map(choice).join('')}
    </div>`;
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
      ${isWindows ? '' : `<div class="sample-area">${widgetPreview(draft.backdrop)}</div>`}
      <div class="settings-body">
        ${themePicker(draft)}
        ${accentPicker(draft)}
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

  function updateSwatches() {
    for (const swatch of dialog.querySelectorAll('.theme-dot'))
      paintTheme(swatch, swatch.dataset.theme, draft.mode);
  }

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
    root.dataset.backdrop = key;
    scenery?.setAttribute('href', '#bg-' + key);
    for (const use of dialog.querySelectorAll('.widget-preview .swatch use')) use.setAttribute('href', '#bg-' + key);
    for (const button of dialog.querySelectorAll('[data-paper]'))
      button.setAttribute('aria-pressed', String(button.dataset.paper === key));
  }

  dialog.oninput = ({target}) => {
    if (target.name === 'mode') {
      draft.mode = target.value;
      updateSwatches();
    }
    if (target.name === 'theme') draft.theme = target.value;
    if (target.name === 'accent') {
      draft.accent = target.value;
      dialog.querySelector('[data-accent-name]').textContent = accents[draft.accent].name;
    }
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

  updateSwatches();
  updateLevel();
  root.append(dialog);
  dialog.showModal();
  const settings = dialog.querySelector('.settings');
  settings.onscroll = () => shade(settings);
  const edges = new ResizeObserver(() => shade(settings));
  edges.observe(settings);
  for (const section of settings.children) edges.observe(section);
  if (!isWindows) {
    bindWidgetPreview(dialog, dev, draft);
    bindUpdatePermission(dialog);
  }
  if (isWindows) dialog.querySelector('[name=theme]:checked').focus({ preventScroll:true });
  return new Promise(resolve => {
    dialog.onclose = () => {
      edges.disconnect();
      dialog.remove();
      if (dialog.returnValue !== 'saved') {
        previewPanel(root, { ...dev.appearance, backdrop:dev.backdrop });
        scenery?.setAttribute('href', '#bg-' + dev.backdrop);
      }
      resolve(dialog.returnValue);
    };
  });
}
