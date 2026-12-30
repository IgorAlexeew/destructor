import test from 'node:test';
import assert from 'node:assert/strict';
import { applyResult, draft, emptyBoard, inverse, locate, saveCommand } from '../../clients/ui/board.js';

const item = (id, from = 'main') => ({ id, title: id, note: '', art: 'coffee', from });
const board = { ...emptyBoard(), revision: 5, main: ['a','b','c'].map(x => item(x)), pile: [item('p', 'pile')] };

test('the first task is the one the owner placed there, even after reordering', () => {
  const next = applyResult(board, 'c', { revision: 6, item: item('c'), index: 0, list: 'main' });
  assert.deepEqual(next.main.map(x => x.id), ['c', 'a', 'b']);
  assert.deepEqual(board.main.map(x => x.id), ['a', 'b', 'c']);
  assert.deepEqual(next.pile, board.pile);
  assert.deepEqual(locate(next, 'b'), { list: 'main', index: 2, item: item('b') });
});

test('finishing the last task never promotes a deferred item', () => {
  const previous = { ...board, main: [item('a')] };
  const result = applyResult(previous, 'a', { revision: 6, item: item('a'), index: 0, list: 'history' });
  assert.deepEqual(result.main, []);
  assert.equal(result.history[0].from, 'main');
  assert.deepEqual(result.pile, previous.pile);
  assert.equal(draft(result, 'main', 'a'), null);
});

test('a change of list preserves text and icon in the inverse operation', () => {
  const card = draft(board, 'main', 'b');
  Object.assign(card, { title: ' Новое имя ', note: ' Описание ', to: 'pile', art: 'book' });
  const command = saveCommand(card);
  assert.deepEqual(command, { action: 'update', id: 'b', to: 'pile', title: 'Новое имя', note: 'Описание', art: 'book' });
  assert.deepEqual(inverse(board, command), { action:'update', id:'b', to:'main', index:1, title:'b', note:'', art:'coffee' });
  const result = applyResult(board, 'b', { revision: 6, list:'pile', index:1, item:item('b', 'pile') });
  assert.deepEqual(result.main.map(x => x.id), ['a','c']);
  assert.deepEqual(result.pile.map(x => x.id), ['p','b']);
});

test('undo uses the original position, including in the pile', () => {
  assert.deepEqual(inverse(board, {action:'complete',id:'p'}), {action:'reopen',id:'p',to:'pile',index:0});
  assert.deepEqual(inverse(board, {action:'move',id:'c'}), {action:'move',id:'c',to:'main',index:2});
  assert.deepEqual(inverse(board, {action:'create'}, 'd'), {action:'delete',id:'d'});
  assert.equal(inverse(board, {action:'delete',id:'b'}), null);
});

test('a no-op retains identity and a skipped revision never changes the list', () => {
  assert.equal(applyResult(board, 'b', { revision:5 }), board);
  assert.throws(() => applyResult(board, 'a', { revision:7 }), /revision/);
  assert.throws(() => applyResult(board, 'a', { revision:6, item:item('b'), list:'main', index:0 }), /position/);
  assert.throws(() => applyResult(board, 'a', { revision:6, item:item('a'), list:'main', index:3 }), /position/);
  assert.deepEqual(applyResult(board,'b',{revision:6}).main, [item('a'),item('c')]);
});
