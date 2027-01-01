import { artButton, icon, quickIcons } from './artwork.js';
import { searchIcons } from './icons.js';

export function browseIcons(root, selected) {
  const dialog = document.createElement('dialog');
  dialog.className = 'library';
  dialog.setAttribute('aria-labelledby', 'library-title');
  dialog.innerHTML = `<header><h2 id="library-title">Значки</h2>
      <button type="button" class="icon" data-do="cancel" aria-label="Закрыть" autofocus>${icon('close')}</button></header>
    <label class="icon-search">${icon('search')}<input type="search" aria-label="Поиск значков"
        placeholder="Найти значок" autocomplete="off" spellcheck="false"></label>
    <div class="icon-groups"></div>`;
  const search = dialog.querySelector('input');
  const results = dialog.querySelector('.icon-groups');
  const render = () => {
    const matches = searchIcons(search.value);
    results.innerHTML = matches.map(([heading, keys]) =>
      `<section><h3>${heading}</h3><div class="palette" role="group" aria-label="${heading}">
      ${keys.map(key => artButton(key, selected)).join('')}</div></section>`).join('') ||
      '<p role="status">Таких значков нет. Попробуй другое слово.</p>';
    results.scrollTop = 0;
  };
  search.addEventListener('input', render);
  search.addEventListener('keydown', e => {
    if (e.key !== 'Enter' || e.isComposing) return;
    // Closing returns focus to “Все значки”. Consume Enter before it can activate that button again.
    e.preventDefault();
    e.stopPropagation();
    results.querySelector('button')?.click();
  });
  dialog.addEventListener('close', () => dialog.remove(), { once:true });
  root.append(dialog);
  render();
  dialog.showModal();
  // Avoid covering the catalogue with the on-screen keyboard as it opens.
  if (!root.classList.contains('android')) search.focus();
}

export function selectIcon(root, key) {
  const dialog = root.querySelector('.library');
  if (dialog) {
    dialog.close();
    root.querySelector('.editor .palette').innerHTML = quickIcons(key);
  }
  for (const button of root.querySelectorAll('.editor [data-art]')) {
    button.setAttribute('aria-pressed', String(button.dataset.art === key));
  }
}
