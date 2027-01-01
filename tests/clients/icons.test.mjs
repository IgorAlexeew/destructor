import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { iconNames, searchIcons, shortcuts } from '../../clients/ui/icons.js';
import { paths } from '../../clients/ui/icon-paths.js';

test('API, quick palette, search and widget share unique icon ids and paths', () => {
  const source = readFileSync(new URL('../../src/Destructor.Domain/TaskItem.cs', import.meta.url), 'utf8');
  const ids = source.match(/enum TaskIcon\s*\{([^}]+)\}/)[1].split(',').map(s=>s.trim().toLowerCase());
  assert.deepEqual(ids.sort(), [...iconNames].sort());
  assert.deepEqual(Object.keys(paths).sort(), [...ids,'plain'].sort());
  const keys = searchIcons('').flatMap(([,items])=>items);
  assert.equal(keys.length, 180);
  assert.deepEqual(keys.sort(), ids.filter(key=>key!=='none'));
  assert.equal(shortcuts.length, 12);
  for (const id of shortcuts) assert.ok(keys.includes(id));
  assert.equal(new Set(keys.map(key=>paths[key][6])).size, keys.length);
  for (const [x,y,left,top,w,h,outline,solid] of Object.values(paths)) {
    assert.ok([x,y,left,top,w,h].every(Number.isFinite));
    assert.ok(w>0 && h>0 && left>=-1 && top>=-1 && left+w<257 && top+h<257);
    for (const d of [outline,solid]) assert.match(d, /^M[\d., a-zA-Z-]+$/);
    assert.notEqual(outline,solid);
  }
});

test('Russian search accepts synonyms, categories, ё and multiple terms', () => {
  const matches = text => searchIcons(text).flatMap(([,keys])=>keys);
  assert.deepEqual(matches('  СТОМАТОЛОГ '), ['tooth']);
  assert.ok(matches('машина').includes('auto'));
  assert.ok(matches('самолет').includes('plane'));
  assert.ok(matches('Путешествия').includes('map'));
  assert.deepEqual(matches('машина стирка'), ['laundry']);
  assert.deepEqual(matches('<unknown>'), []);
});
