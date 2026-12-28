import { AppUpdatePanel as KitAppUpdatePanel, type UpdateSourceOption } from '@launcher-kit/ui';
import { isWebView2, rpc } from '../bridge/client';
import type { AppUpdateInfo } from '../bridge/types';
import { useLauncherStore } from '../store/useLauncherStore';

const SOURCE_OPTIONS: ReadonlyArray<UpdateSourceOption> = [
  {
    id: 'mirror',
    name: '加速镜像优先（推荐）',
    description: '优先国内加速镜像，失败自动切换 GitHub',
  },
  {
    id: 'direct',
    name: 'GitHub 直连优先',
    description: '直连 GitHub，失败自动切换加速镜像',
  },
];

export function AppUpdatePanel() {
  const settings = useLauncherStore((s) => s.settings);
  const availableUpdate = useLauncherStore((s) => s.availableUpdate);
  const setAvailableUpdate = useLauncherStore((s) => s.setAvailableUpdate);
  const updateSettings = useLauncherStore((s) => s.updateSettings);

  const useMirror = settings?.useUpdateMirror ?? true;

  return (
    <KitAppUpdatePanel
      native={isWebView2()}
      modeBadge={useMirror ? '镜像优先 · GitHub 兜底' : 'GitHub 直连优先'}
      sourceLabel="更新下载源"
      sources={SOURCE_OPTIONS}
      selectedSourceId={useMirror ? 'mirror' : 'direct'}
      onSelectSource={(id) => void updateSettings({ useUpdateMirror: id === 'mirror' })}
      initialUpdate={availableUpdate}
      onUpdateChange={(next) => setAvailableUpdate(next?.available ? next : null)}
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
