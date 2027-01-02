import { call, on, isWindows } from './platform.js';
import { bindWidgetPreview, widgetPreview } from './widget-preview.js';
import { icon, labelText, papers, northArt, edgeLandscape } from './artwork.js';
import { palettes } from './palettes.js';
import { shade } from './view.js';

const { themes, accents } = palettes;
const modes = { dark:'Тёмный', light:'Светлый' };
const limit = isWindows ? 80 : 22;

export function preferences(value) {
  const level = value?.transparency;
  const theme = Object.hasOwn(themes, value?.theme) ? value.theme : 'night';
  return {
    theme,
    mode:Object.hasOwn(modes, value?.mode) ? value.mode : theme === 'frost' ? 'light' : 'dark',
    accent:Object.hasOwn(accents, value?.accent) ? value.accent : 'orange',
    transparent:value?.transparent === true,
    transparency:Number.isInteger(level) && level > 0 && level <= limit ? level : isWindows ? 50 : 16,
    ...(isWindows && {
      blur:Number.isInteger(value?.blur) && value.blur >= 0 && value.blur <= 100 ? value.blur : 30,
      grayEdge:value?.grayEdge === true
    })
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

export function previewPanel(root, appearance) {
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
  root.toggleAttribute('data-translucent', appearance.transparent);
  tint(root, appearance);
  call('previewAppearance', appearance).catch(() => setGlassAvailable(false));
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

const edgeLabels = { accent:'В цвет акцента', gray:'Серая' };

function edgePicker(draft) {
  const selected = draft.grayEdge ? 'gray' : 'accent';
  const option = ([key, label]) => `<label class="edge-option" title="${label}">
    <input type="radio" name="edge" aria-label="${label}" value="${key}" ${key === selected ? 'checked' : ''}>
    ${edgeLandscape}
    <span class="edge-mark" aria-hidden="true">${icon('check')}</span>
  </label>`;
  return `<div class="edge-picker" role="radiogroup" aria-labelledby="edge-label">
    <div class="edge-caption">
      <h3 id="edge-label">Полоска у края</h3>
      <small data-edge-name>${edgeLabels[selected]}</small>
    </div>
    <div class="edge-options">${Object.entries(edgeLabels).map(option).join('')}</div>
  </div>`;
}

function glassControls(draft) {
  const level = (key, label, min, max) => `<label class="level">
    ${isWindows ? labelText(label) : ''}
    <input type="range" min="${min}" max="${max}" value="${draft[key]}" name="${key}" aria-label="${label}">
    <output></output>
  </label>`;
  return `<div class="glass-controls">
    <label class="glass-toggle">${labelText(isWindows ? 'Стекло' : 'Прозрачность виджета')}
      <input type="checkbox" role="switch" name="transparent" ${draft.transparent ? 'checked' : ''}>
    </label>
    <div class="glass-levels">
      ${level('transparency', 'Прозрачность', 1, limit)}
      ${isWindows ? level('blur', 'Размытие', 0, 100) : ''}
    </div>
    ${isWindows ? '<p class="unavailable">Сейчас фон непрозрачный. Для стекла нужна Windows 11 с включёнными эффектами прозрачности и без контрастной темы.</p>' : ''}
  </div>`;
}

function controls(draft) {
  return `<header><h2 id="appearance-title">${isWindows ? 'Оформление панели' : 'Оформление'}</h2>
      <button type="button" data-dismiss aria-label="Закрыть без изменений">${icon('close')}</button></header>
    <div class="settings">
      ${isWindows ? '' : `<div class="sample-area">${widgetPreview(draft.backdrop)}</div>`}
      <div class="settings-body">
        ${themePicker(draft)}
        ${accentPicker(draft)}
        ${isWindows ? edgePicker(draft) : ''}
        ${glassControls(draft)}
        ${isWindows ? '' : `${wallpapers(draft)}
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
  const sliders = dialog.querySelectorAll('.level input');
  const warning = dialog.querySelector('[role=alert]');
  const scenery = root.querySelector('.scenery use');

  function updateSwatches() {
    for (const swatch of dialog.querySelectorAll('.theme-dot'))
      paintTheme(swatch, swatch.dataset.theme, draft.mode);
  }

  function updateLevel() {
    for (const slider of sliders) {
      const value = draft[slider.name];
      slider.disabled = !draft.transparent;
      slider.setAttribute('aria-valuetext', value + '%');
      slider.style.setProperty('--fill', (value - slider.min) * 100 / (slider.max - slider.min) + '%');
      slider.closest('.level').querySelector('output').value = draft.transparent ? value + '%' : 'Выкл.';
    }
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
    if (target.name === 'edge') {
      draft.grayEdge = target.value === 'gray';
      dialog.querySelector('[data-edge-name]').textContent = edgeLabels[target.value];
    }
    if (target.type === 'range') draft[target.name] = target.valueAsNumber;
    updateLevel();
    previewPanel(root, draft);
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
  // Reserve the entire tab row even when an offline or update strip moves it down.
  const tabs = isWindows && root.querySelector('.route');
  const edges = new ResizeObserver(() => {
    if (tabs) {
      const bottom = tabs.getBoundingClientRect().bottom + parseFloat(getComputedStyle(tabs).marginBottom);
      const room = root.clientHeight - Math.ceil(bottom);
      dialog.style.height = room >= 340 ? room + 'px' : '100%';
    }
    shade(settings);
  });
  if (tabs) {
    edges.observe(tabs);
    edges.observe(tabs.parentElement);
  }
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
