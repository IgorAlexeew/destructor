// Lists are always ordered. Positions only exist at the HTTP boundary.
export const lists = ['main', 'pile', 'history'];
export const iconNames = ['none','document','camera','package','coffee','light','auto','mail','house','tools','book','pine','sail'];
export const uuid = /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i;

export function emptyBoard() {
  return { revision: null, main: [], pile: [], history: [], updated: 0 };
}

export function locate(board, id) {
  for (const list of lists) {
    const index = board[list].findIndex(item => item.id === id);
    if (index >= 0) return { list, index, item: board[list][index] };
  }
  return null;
}

export function draft(board, list, id) {
  const match = id && locate(board, id);
  if (id && (!match || match.list === 'history')) return null;
  const item = match?.item;
  const from = match?.list || list;
  return { id: item?.id, from, to: from, title: item?.title || '', note: item?.note || '',
    art: item?.art || 'none', revision: board.revision };
}

export function saveCommand(card) {
  return { action: card.id ? 'update' : 'create', id: card.id, to: card.to,
    title: card.title.trim(), note: card.note.trim(), art: card.art };
}

// Build undo from the acknowledged change and the exact preceding order.
// Never restore a cached copy over a newer revision belonging to another device.
export function inverse(board, command, resultId) {
  if (command.action === 'create') return { action: 'delete', id: resultId };
  const old = locate(board, command.id);
  if (!old) return null;
  const { item, index, list } = old;
  const id = item.id;
  switch (command.action) {
    case 'complete': return { action: 'reopen', id, to: list, index };
    case 'reopen': return { action: 'complete', id };
    case 'move': return { action: 'move', id, to: list, index };
    case 'update': return { action: 'update', id, to: list, index, title: item.title, note: item.note, art: item.art };
    default: return null;
  }
}

export function applyResult(previous, id, result) {
  if (result.revision === previous.revision) return previous;
  if (result.revision !== previous.revision + 1) throw new Error('revision');
  const next = { ...previous, revision: result.revision, updated: Date.now() };
  const current = locate(previous, id);
  if (current) next[current.list] = previous[current.list].filter(t => t.id !== id);
  if (result.item) {
    const { item, index, list } = result;
    if (item.id !== id || !Number.isInteger(index) || index < 0 || index > next[list].length) {
      throw new Error('position');
    }
    const items = next[list].slice();
    items.splice(index, 0, item);
    next[list] = items;
  }
  return next;
}
