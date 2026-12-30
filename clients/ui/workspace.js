import { emptyBoard, locate, inverse, applyResult } from './board.js';
import { TaskApi, ApiError } from './task-api.js';

// Keep requests ordered, and distinguish a lost acknowledgment from a rejected write.
export class Workspace {
  constructor(call) {
    this.call = call;
    this.api = new TaskApi(args => call('tasks', args));
    this.board = emptyBoard();
    this.undo = null;
    this.offline = false;
    this.epoch = 0;
  }
  load(cache) {
    this.epoch++;
    this.cacheFailed = false;
    this.undo = null;
    this.board = cache || emptyBoard();
    this.offline = false;
    this.uncertain = false;
  }
  async store(board) {
    const epoch = this.epoch;
    if (this.undo && this.undo.revision !== board.revision) this.undo = null;
    this.board = board;
    this.offline = false;
    this.uncertain = false;
    try {
      await this.call('cache', board);
      if (epoch === this.epoch) this.cacheFailed = false;
    } catch { if (epoch === this.epoch) this.cacheFailed = true; }
  }
  async refresh() {
    const current = this.board;
    const epoch = this.epoch;
    try {
      const updated = await this.api.read(current);
      if (current !== this.board || this.epoch !== epoch) return false;
      const changed = current.revision !== updated.revision || this.offline;
      if (changed || this.cacheFailed) await this.store(updated);
      else {
        this.board = updated;
        this.uncertain = false;
      }
      return changed && epoch === this.epoch;
    } catch (error) {
      if (current !== this.board || this.epoch !== epoch) return false;
      if (!error.status || error.status >= 500) this.offline = true;
      throw error;
    }
  }
  async apply(command, revision, undoing = false) {
    if (this.uncertain || revision !== this.board.revision) throw new ApiError(412, 'revision_conflict');
    const before = this.board, epoch = this.epoch;
    let result;
    try {
      result = await this.api.change(revision, command);
      if (epoch !== this.epoch) return false;
      const id = command.id || result.item.id;
      const next = applyResult(before, id, result);
      if (next === before) return false;
      const reverse = !undoing && inverse(before, command, id);
      this.undo = reverse ? { command: reverse, revision: next.revision, id } : null;
      await this.store(next);
      return epoch === this.epoch;
    } catch (error) {
      if (epoch !== this.epoch) return false;
      if (!error.status || error.status >= 500 || [404,412].includes(error.status)) {
        this.uncertain = true;
        this.undo = null;
      }
      throw error;
    }
  }
  canUpdate(card) {
    if (!card.id) return true;
    const match = locate(this.board, card.id);
    return !!match && match.list !== 'history';
  }
}
