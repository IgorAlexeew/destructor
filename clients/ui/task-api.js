import { emptyBoard, lists, uuid, iconNames } from './board.js';

const wire = { main:'required', pile:'pile', history:'completed' };
export const pageSize = 100;

export class ApiError extends Error {
  constructor(status, code) {
    super(code);
    this.status = status;
  }
}

function unpack(task) {
  if (!uuid.test(task.id) || typeof task.title !== 'string' || (task.notes != null && typeof task.notes !== 'string') ||
      !['required','pile'].includes(task.list)) throw new Error('task');
  const from = task.list === 'required' ? 'main' : 'pile';
  return {
    list: task.completedAt ? 'history' : from,
    index: task.completedAt ? 0 : task.position - 1,
    item: { id: task.id, title: task.title, note: task.notes || '',
      art: iconNames.includes(task.icon) ? task.icon : 'none', from }
  };
}

function requestFor(c) {
  if (c.action !== 'create' && !uuid.test(c.id)) throw new Error('id');
  const path = 'tasks/' + c.id;
  const position = c.index == null ? undefined : c.index + 1;
  const placement = { list: wire[c.to], position };
  const content = { ...placement, title: c.title, notes: c.note || null, icon: c.art };
  switch (c.action) {
    case 'create': return { method: 'POST', path: 'tasks', body: content };
    case 'update': return { method: 'PUT', path, body: content };
    case 'move': return { method: 'PUT', path: path + '/placement', body: placement };
    case 'complete': return { method: 'POST', path: path + '/complete' };
    case 'reopen': return { method: 'POST', path: path + '/reopen' + (position ? '?position=' + position : '') };
    case 'delete': return { method: 'DELETE', path };
    default: throw new Error('command');
  }
}

export class TaskApi {
  constructor(send) { this.send = send; }

  async request(args) {
    const response = await this.send(args);
    const { status, data } = response;
    if (status === 304) return null;
    if (![200,201,204].includes(status)) throw new ApiError(status, data?.code || 'network');
    return response;
  }

  async read(cached) {
    // All pages must belong to one board revision. Retry reads only.
    for (let attempt = 0; attempt < 3; attempt++) {
      const board = emptyBoard();
      const seen = new Set();
      let changed = false;
      for (const list of lists) {
        const view = wire[list];
        let offset = 0;
        do {
          const path = `tasks?view=${view}&offset=${offset}&limit=${pageSize}`;
          const conditional = attempt === 0 && list === 'main' && offset === 0;
          const page = await this.request({ method: 'GET', path, revision: conditional ? cached.revision : null });
          if (!page && conditional && cached.revision !== null) return { ...cached, updated: Date.now() };
          const data = page?.data;
          if (!Number.isSafeInteger(data?.revision) || data.view !== view || data.offset !== offset) throw new Error('page');
          if (board.revision === null) board.revision = data.revision;
          if (data.revision !== board.revision) { changed = true; break; }
          const total = data.counts[view];
          if (!Number.isSafeInteger(total) || total < offset ||
              data.items.length !== Math.min(pageSize, total - offset)) throw new Error('count');
          for (const task of data.items) {
            const entry = unpack(task);
            if (entry.list !== list || (list !== 'history' && entry.index !== offset) || seen.has(task.id)) throw new Error('order');
            board[list].push(entry.item);
            seen.add(task.id);
            offset++;
          }
          if (offset >= total) break;
        } while (true);
        if (changed) break;
      }
      if (!changed) return { ...board, updated: Date.now() };
    }
    throw new ApiError(412, 'revision_conflict');
  }

  async change(revision, command) {
    if (!Number.isSafeInteger(revision)) throw new Error('uninitialized');
    const { status, data, revision: tag } = await this.request({ ...requestFor(command), revision });
    if (status === 204) return { revision: tag };
    return { ...unpack(data.item), revision: data.revision };
  }
}
