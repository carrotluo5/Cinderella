import { useEffect, useState } from 'react';
import { AppUpdatePanel as KitAppUpdatePanel, type UpdateSourceOption } from '@launcher-kit/ui';
import { isWebView2, rpc } from '../bridge/client';
import type { AppUpdateInfo, UpdateMirrorInfo } from '../bridge/types';
import { useLauncherStore } from '../store/useLauncherStore';

const SOURCE_OPTIONS: ReadonlyArray<UpdateSourceOption> = [
  {
    id: 'mirror',
    name: '加速镜像优先（推荐）',
    description: '优先使用内置国内加速镜像，失败时自动切换并以 GitHub 直连兜底。',
  },
  {
    id: 'direct',
    name: 'GitHub 直连优先',
    description: '优先直接连接 GitHub 官方源，失败时回退内置加速镜像。',
  },
];

export function AppUpdatePanel() {
  const settings = useLauncherStore((s) => s.settings);
  const updateSettings = useLauncherStore((s) => s.updateSettings);
  const [mirrors, setMirrors] = useState<UpdateMirrorInfo[]>([]);

  const useMirror = settings?.useUpdateMirror ?? true;

  useEffect(() => {
    void rpc<UpdateMirrorInfo[]>('app.getUpdateMirrors')
      .then((list) => {
        if (Array.isArray(list)) setMirrors(list);
      })
      .catch(() => {});
  }, []);

  const mirrorHost = (prefix: string) => {
    try {
      return new URL(prefix).hostname;
    } catch {
      return prefix;
    }
  };

  const routeChainText = mirrors.length > 0
    ? useMirror
      ? `线路顺序：${mirrors.map((m) => mirrorHost(m.prefix)).join(' → ')} → GitHub 直连`
      : `线路顺序：GitHub 直连 → ${mirrors.map((m) => mirrorHost(m.prefix)).join(' → ')}`
    : useMirror
      ? '线路顺序：内置加速镜像 → GitHub 直连'
      : '线路顺序：GitHub 直连优先';

  return (
    <KitAppUpdatePanel
      native={isWebView2()}
      modeBadge={useMirror ? '镜像优先 · GitHub 兜底' : 'GitHub 直连优先'}
      sourceLabel="更新下载源"
      sources={SOURCE_OPTIONS}
      selectedSourceId={useMirror ? 'mirror' : 'direct'}
      onSelectSource={(id) => void updateSettings({ useUpdateMirror: id === 'mirror' })}
      routeChainText={routeChainText}
      checkingText={
        useMirror
          ? '正在通过加速镜像检查最新版本（失败自动回退 GitHub）…'
          : '正在直连 GitHub 检查最新版本…'
      }
      downloadingText="正在下载并校验更新包（SHA-256 与文件清单）…"
      onCheck={() => rpc<AppUpdateInfo>('app.checkUpdate', { useMirror })}
      onPrepare={() => rpc<AppUpdateInfo>('app.prepareUpdate', { useMirror })}
      onInstall={async () => {
        await rpc('app.installUpdate');
      }}
      onOpenExternal={async (url) => {
        await rpc('app.openExternal', { url });
      }}
    />
  );
}
