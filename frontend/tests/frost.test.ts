import assert from 'node:assert/strict';
import { test } from 'node:test';
import { centerCrop, createFrost } from '../src/utils/frost.ts';

test('centerCrop matches centered cover scaling for landscape and portrait media', () => {
  const land = centerCrop(1920, 1080, 1152, 716);
  assert.ok(Math.abs(land.height - 1080) < 0.01);
  assert.ok(land.x > 0);
  assert.equal(land.y, 0);

  const port = centerCrop(1080, 1920, 1152, 716);
  assert.ok(Math.abs(port.width - 1080) < 0.01);
  assert.equal(port.x, 0);
  assert.ok(port.y > 0);
});

test('createFrost registers and removes capture listeners with options object (Node 22 safe)', () => {
  const removed = [];
  const added = [];
  const stage = {
    querySelector: () => null,
    querySelectorAll: () => [],
    getBoundingClientRect: () => ({ left: 0, top: 0, width: 1152, height: 716 }),
    addEventListener: (type, _fn, opts) => added.push({ type, opts }),
    removeEventListener: (type, _fn, opts) => removed.push({ type, opts }),
  };

  const origResizeObserver = globalThis.ResizeObserver;
  const origDocument = globalThis.document;
  globalThis.ResizeObserver = class {
    observe() {}
    disconnect() {}
  };
  globalThis.document = {
    hidden: false,
    addEventListener() {},
    removeEventListener() {},
    createElement: () => ({ width: 0, height: 0, getContext: () => ({ clearRect() {}, drawImage() {} }) }),
  };

  try {
    const frost = createFrost();
    const detach = frost.connect(stage as unknown as HTMLDivElement, 'https://tpl-cn.cinderella.local/hero.png');
    assert.ok(added.some((e) => e.type === 'load' && e.opts?.capture === true));
    assert.ok(added.some((e) => e.type === 'error' && e.opts?.capture === true));
    detach?.();
    assert.ok(removed.some((e) => e.type === 'load' && e.opts?.capture === true));
    assert.ok(removed.some((e) => e.type === 'error' && e.opts?.capture === true));
  } finally {
    globalThis.ResizeObserver = origResizeObserver;
    globalThis.document = origDocument;
  }
});
