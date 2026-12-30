import test from 'node:test';
import assert from 'node:assert/strict';
import { emptyBoard } from '../../clients/ui/board.js';
import { TaskApi } from '../../clients/ui/task-api.js';
import { Workspace } from '../../clients/ui/workspace.js';

const id = n => '55555555-f1de-489e-af00-' + String(n).padStart(12,'0');
const record = (n = 1) => ({ id:id(n), title:'Дело ' + n, icon:'house', position:n, list:'required' });
function page(request, revision = 4, total = 1) {
  const query = new URL(request.path, 'https://example.invalid').searchParams;
  const offset = Number(query.get('offset'));
  const view = query.get('view');
  const counts = { required: total, pile: 0, completed: 0 };
  const items = Array.from({length:Math.min(counts[view] - offset,100)},(_,i) => record(i + offset + 1));
  return { status:200, data:{revision,view,offset,counts,items} };
}

test('304 preserves the identical arrays and does not request the other lists', async () => {
  const cached = { ...emptyBoard(), revision:1 };
  let reads = 0;
  const api = new TaskApi(req => { reads++; assert.equal(req.revision,1); return {status:304}; });
  const next = await api.read(cached);
  assert.equal(next.pile,cached.pile);
  assert.ok(next.updated > 0);
  assert.equal(reads,1);
});

test('pagination does not mix revisions while another device is editing', async () => {
  let reads = 0;
  const api = new TaskApi(req => page(req, ++reads === 1 ? 3 : 4, 201));
  const result = await api.read(emptyBoard());
  assert.equal(result.revision,4);
  assert.equal(result.main.length,201);
  assert.equal(result.main[200].id,id(201));
  assert.equal(reads,7);
});

test('invalid input and changing pages have a bounded number of reads', async () => {
  let reads = 0;
  const api = new TaskApi(req => page(req, ++reads));
  await assert.rejects(api.read(emptyBoard()), {status:412});
  assert.equal(reads,6);
  const outOfOrder = new TaskApi(req => {
    const reply = page(req);
    reply.data.items[0].position = 2;
    return reply;
  });
  await assert.rejects(outOfOrder.read(emptyBoard()), /order/);
});

test('the wire contract uses one-based positions and sends the expected revision on each write', async () => {
  const requests = [];
  const api = new TaskApi(req => {
    requests.push(req);
    return { status:200, data:{item:record(),revision:8} };
  });
  await api.change(7,{action:'move',to:'pile',id:id(1),index:0});
  await api.change(7,{action:'reopen',id:id(1),index:1});
  await api.change(7,{action:'update',id:id(1),title:'Запись',note:'',art:'camera',to:'main'});
  assert.deepEqual(requests[0],{method:'PUT',path:'tasks/'+id(1)+'/placement',revision:7,body:{list:'pile',position:1}});
  assert.equal(requests[1].path,'tasks/'+id(1)+'/reopen?position=2');
  assert.deepEqual(JSON.parse(JSON.stringify(requests[2].body)),{list:'required',title:'Запись',notes:null,icon:'camera'});
  await assert.rejects(api.change(null,{action:'create'}), /uninitialized/);
});

test('a delayed response after logout cannot repopulate the snapshot', async () => {
  let release;
  const barrier = new Promise(resolve => { release = resolve; });
  const store = new Workspace(async (op, req) => {
    assert.equal(op,'tasks');
    await barrier;
    return page(req);
  });
  const work = store.refresh();
  store.load(null);
  release();
  assert.equal(await work,false);
  assert.deepEqual(store.board,emptyBoard());
});

test('a lost acknowledgment is never automatically retried, even when cache storage fails', async () => {
  let writes = 0;
  const store = new Workspace(async (op, req) => {
    if (op === 'cache') throw new Error('disk');
    if (req.method === 'GET') return page(req, writes ? 5 : 4);
    writes++;
    throw new Error('offline');
  });
  await store.refresh();
  assert.ok(store.cacheFailed);
  const command = { action:'complete', id:id(1) };
  await assert.rejects(store.apply(command,4),/offline/);
  assert.ok(store.uncertain);
  await assert.rejects(store.apply(command,4),{status:412});
  await store.refresh();
  assert.equal(store.uncertain,false);
  assert.equal(store.board.revision,5);
  assert.equal(writes,1);
});

test('a revision from another device expires undo and prevents overwriting that change', async () => {
  let revision = 4;
  const store = new Workspace(async (op,req) => {
    if (op === 'cache') return;
    if (req.method === 'GET') return page(req, revision);
    return {status:200,data:{revision:++revision,item:{...record(),completedAt:'2026-12-30T00:00:00Z',position:null}}};
  });
  await store.refresh();
  await store.apply({ action:'complete',id:id(1) },4);
  assert.equal(store.board.history.length,1);
  const undo = store.undo;
  assert.equal(undo.command.index,0);
  revision++;
  await store.refresh();
  assert.equal(store.undo,null);
  await assert.rejects(store.apply(undo.command,undo.revision,true),{status:412});
});

test('a late write or cache error cannot change the new account even with matching revisions', async () => {
  for (const delay of ['write','cache']) {
    let release, started;
    const barrier = new Promise(resolve => { release = resolve; });
    const waiting = new Promise(resolve => { started = resolve; });
    const store = new Workspace(async op => {
      if (op === 'cache') {
        started();
        await barrier;
        throw new Error('disk');
      }
      if (delay === 'write') {
        started();
        await barrier;
      }
      return { status:201, data:{ item:record(), revision:1 } };
    });
    store.load({ ...emptyBoard(), revision:0 });
    const pending = store.apply({ action:'create', title:'Первая', to:'main', art:'none' },0);
    await waiting;
    const second = { ...emptyBoard(), revision:0 };
    store.load(second);
    release();
    assert.equal(await pending,false);
    assert.equal(store.board,second);
    assert.equal(store.undo,null);
    assert.equal(store.cacheFailed,false);
    assert.equal(store.uncertain,false);
  }
});
