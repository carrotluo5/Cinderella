import assert from 'node:assert/strict';
import { test } from 'node:test';
import { resolveThemeTokens } from '../src/theme/serverThemes.ts';
import { matchesServerScope } from '../src/utils/toolIcons.ts';
import { formatBytes, formatChannelName, formatDuration, formatShortHash } from '../src/utils/format.ts';
import { resolveEffectiveAccountId, useLauncherStore } from '../src/store/useLauncherStore.ts';
import { bindModalEscape } from '../src/components/modals/ModalHost.tsx';
import type { AccountState } from '../src/bridge/types.ts';

test('resolveThemeTokens maps CN/Bilibili/Global and explicit theme overrides', () => {
  assert.equal(resolveThemeTokens('server', 'cn').accent, '#84BDF7');
  assert.equal(resolveThemeTokens('server', 'bilibili').accent, '#FB7299');
  assert.equal(resolveThemeTokens('server', 'global').accent, '#E8D5A3');
  assert.equal(resolveThemeTokens('azure', 'global').accent, '#84BDF7');
  assert.equal(resolveThemeTokens('champagne', 'cn').accent, '#E8D5A3');
});

test('matchesServerScope handles global, single, and comma-separated scopes', () => {
  assert.equal(matchesServerScope('', 'cn'), true);
  assert.equal(matchesServerScope(undefined, 'bilibili'), true);
  assert.equal(matchesServerScope('cn,bilibili', 'cn'), true);
  assert.equal(matchesServerScope('cn, bilibili', 'bilibili'), true);
  assert.equal(matchesServerScope('cn,bilibili', 'global'), false);
  assert.equal(matchesServerScope('global', 'global'), true);
  assert.equal(matchesServerScope('global', 'bilibili'), false);
});

test('resolveEffectiveAccountId prefers valid selection, then default, then first usable', () => {
  const state: AccountState = {
    serverId: 'cn',
    enabled: true,
    sdkDirExists: true,
    hasMasterKey: true,
    isGameRunning: false,
    defaultAccountId: 'b',
    activeSlotId: 'a',
    inspectionError: '',
    activeDetected: null,
    cachedDetected: [],
    accounts: [
      { id: 'a', remark: 'A', enabled: true, isDefault: false, isActiveNow: true, hasSnapshot: true, sdkUidHash: '', nickname: '', channelName: 'mobile', gameServerId: '975', roleId: '', userLoginTime: 0, expireTime: 0, isExpired: false, lastCapturedAt: '' },
      { id: 'b', remark: 'B', enabled: true, isDefault: true, isActiveNow: false, hasSnapshot: true, sdkUidHash: '', nickname: '', channelName: 'bilibili', gameServerId: '975', roleId: '', userLoginTime: 0, expireTime: 0, isExpired: false, lastCapturedAt: '' },
      { id: 'c', remark: 'C', enabled: true, isDefault: false, isActiveNow: false, hasSnapshot: false, sdkUidHash: '', nickname: '', channelName: '', gameServerId: '', roleId: '', userLoginTime: 0, expireTime: 0, isExpired: false, lastCapturedAt: '' },
    ],
  };

  assert.equal(resolveEffectiveAccountId(state, 'a'), 'a');
  assert.equal(resolveEffectiveAccountId(state, 'c'), 'b');
  assert.equal(resolveEffectiveAccountId(state, undefined), 'b');
  assert.equal(resolveEffectiveAccountId({ ...state, defaultAccountId: 'c' }, undefined), 'a');
});

test('bindModalEscape closes on Escape unless composing, prevented, or detached', () => {
  let listener: ((ev: KeyboardEvent) => void) | undefined;
  let closed = 0;
  const fakeWindow = {
    addEventListener: (_t: string, fn: EventListenerOrEventListenerObject) => { listener = fn as (ev: KeyboardEvent) => void; },
    removeEventListener: () => { listener = undefined; },
  };
  const detach = bindModalEscape(fakeWindow as unknown as Window, () => { closed++; });

  listener?.({ key: 'Escape', defaultPrevented: true, isComposing: false, preventDefault() {} } as KeyboardEvent);
  listener?.({ key: 'Escape', defaultPrevented: false, isComposing: true, preventDefault() {} } as KeyboardEvent);
  assert.equal(closed, 0);

  let prevented = false;
  listener?.({ key: 'Escape', defaultPrevented: false, isComposing: false, preventDefault() { prevented = true; } } as KeyboardEvent);
  assert.equal(closed, 1);
  assert.equal(prevented, true);

  detach();
  assert.equal(listener, undefined);
});

test('format helpers map channels, durations, and hashes cleanly', () => {
  assert.equal(formatChannelName('mobile'), '官服手机');
  assert.equal(formatChannelName('bilibili'), 'B站账号');
  assert.equal(formatDuration(0), '0 分钟');
  assert.equal(formatDuration(1800), '30 分钟');
  assert.equal(formatDuration(5400), '1.5 小时');
  assert.equal(formatShortHash('FD7BA1CED5DA1234'), 'FD7BA1CE');
  assert.equal(formatBytes(0), '0 B');
  assert.equal(formatBytes(512), '512 B');
  assert.equal(formatBytes(1024), '1.0 KB');
  assert.equal(formatBytes(5 * 1024 * 1024), '5.0 MB');
});

test('useLauncherStore setAvailableUpdate stores and clears update info', () => {
  const store = useLauncherStore.getState();
  assert.equal(store.availableUpdate, null);
  const sample = {
    currentVersion: '0.2.0',
    latestVersion: '0.3.0',
    available: true,
    releaseUrl: 'https://github.com/example/releases/tag/v0.3.0',
    downloadBytes: 1024,
    sourceName: 'GitHub',
  };
  store.setAvailableUpdate(sample);
  assert.deepEqual(useLauncherStore.getState().availableUpdate, sample);
  store.setAvailableUpdate(null);
  assert.equal(useLauncherStore.getState().availableUpdate, null);
});
