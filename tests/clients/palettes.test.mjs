import test from 'node:test';
import assert from 'node:assert/strict';
import { palettes } from '../../clients/ui/palettes.js';

function luminance(hex) {
  const values = hex.slice(1).match(/../g).map(pair => Number.parseInt(pair,16) / 255)
    .map(v => v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4);
  return .2126 * values[0] + .7152 * values[1] + .0722 * values[2];
}

function contrast(a, b) {
  const x = luminance(a), y = luminance(b);
  return (Math.max(x,y) + .05) / (Math.min(x,y) + .05);
}

test('each palette has readable text in both modes and accepts all accents', () => {
  const {themes, accents} = palettes;
  assert.ok(Object.keys(themes).length >= 9);
  assert.ok(Object.keys(accents).length >= 7);
  for (const [name, theme] of Object.entries(themes)) {
    assert.ok(luminance(theme.dark.base) < luminance(theme.light.base));
    for (const mode of ['dark','light']) {
      const {base, sheet, start, end, paper, ink, fg} = theme[mode];
      const id = name + '/' + mode;
      assert.ok(contrast(ink, paper) >= 4.5, id + ' priority card');
      for (const surface of [base, sheet, start, end]) {
        assert.ok(contrast(fg, surface) >= 4.5, id + ' task text');
        for (const [key, {bright, deep, sun}] of Object.entries(accents)) {
          assert.ok(contrast(mode === 'light' ? deep : bright, surface) >= 4.5, id + ' ' + key);
          assert.ok(contrast(mode === 'light' ? deep : sun, ink) >= 3, id + ' task icon ' + key);
        }
      }
    }
  }
});
