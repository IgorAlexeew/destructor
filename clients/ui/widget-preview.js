import { call, on } from './platform.js';
import { pageSize } from './task-api.js';
import { northArt } from './artwork.js';

export function widgetPreview(paper) {
  return `<div class="widget-heading">
    <h3>Виджет</h3>
    <div class="preview-size" role="group" aria-label="Размер для предпросмотра">
      <button type="button" data-size="auto" aria-pressed="true" aria-label="Текущий размер">Авто</button>
      ${[['narrow','Узкий',10,16],['wide','Широкий',20,11],['tall','Высокий',15,19]].map(([key,title,w,h]) =>
        `<button type="button" data-size="${key}" aria-label="${title}" title="${title}" aria-pressed="false">
          <svg viewBox="0 0 24 24" aria-hidden="true"><rect x="${12-w/2}" y="${12-h/2}" width="${w}" height="${h}" rx="3"/></svg>
        </button>`).join('')}
    </div>
  </div>
  <button type="button" class="widget-preview" aria-label="Увеличить предпросмотр виджета" aria-expanded="false">
    ${northArt(paper, true)}
    <span class="widget-layers"></span>
    <span class="preview-error" hidden>Повторить предпросмотр</span>
  </button>`;
}

async function image(source) {
  if (!source?.startsWith('data:image/png;base64,')) throw new Error('invalid preview');
  const img = new Image();
  img.alt = '';
  img.src = source;
  await img.decode();
  return img;
}

export function bindWidgetPreview(dialog, dev, draft) {
  const preview = dialog.querySelector('.widget-preview');
  const sizes = dialog.querySelector('.preview-size');
  let size = 'auto';
  const layers = preview.querySelector('.widget-layers');
  const error = preview.querySelector('.preview-error');
  let pending = false;
  async function render() {
    // Limit native inflation and PNG encoding to one request at a time.
    if (preview.getAttribute('aria-busy') === 'true') {
      pending = true;
      return;
    }
    pending = false;
    preview.setAttribute('aria-busy', 'true');
    error.hidden = true;
    try {
      const tasks = dev.board.main;
      const result = await call('widgetPreview', {
        theme:draft.theme, mode:draft.mode, accent:draft.accent, size,
        offline:dev.offline, loaded:dev.board.revision !== null, count:tasks.length,
        items:tasks.slice(0, pageSize).map(({title, art}) => ({title, art}))
      });
      if (!dialog.open || pending) return;
      const pictures = await Promise.all([image(result.background), image(result.content)]);
      if (!dialog.open || pending) return;
      sizes.firstElementChild.setAttribute('aria-label', result.installed ? 'Текущий размер' : 'Стандартный размер');
      layers.replaceChildren(...pictures);
      if (!matchMedia('(prefers-reduced-motion: reduce)').matches)
        layers.animate([{opacity:.78}, {opacity:1}], {duration:160, easing:'ease-out'});
    } catch {
      if (!dialog.open || pending) return;
      layers.replaceChildren();
      error.hidden = false;
    } finally {
      preview.setAttribute('aria-busy', 'false');
      if (dialog.open && pending) render();
    }
  }

  sizes.onclick = event => {
    const button = event.target.closest('button');
    if (!button || size === button.dataset.size) return;
    size = button.dataset.size;
    for (const option of sizes.children) option.setAttribute('aria-pressed', String(option === button));
    render();
  };
  preview.onclick = () => {
    if (!error.hidden) return render();
    const expanded = preview.getAttribute('aria-expanded') !== 'true';
    if (expanded) dialog.querySelector('.settings').scrollTop = 0;
    preview.setAttribute('aria-expanded', String(expanded));
    preview.setAttribute('aria-label', expanded ? 'Уменьшить предпросмотр виджета' : 'Увеличить предпросмотр виджета');
  };
  // The launcher can resize a widget while this sheet remains open.
  const resize = () => { if (dialog.open && size === 'auto') render(); };
  const unsubscribe = on('active', active => { if (active) resize(); });
  window.addEventListener('resize', resize);
  dialog.addEventListener('close', () => {
    unsubscribe();
    window.removeEventListener('resize', resize);
  }, {once:true});
  dialog.addEventListener('change', ({target}) => {
    if (['theme','mode','accent'].includes(target.name)) render();
  });
  render();
}
