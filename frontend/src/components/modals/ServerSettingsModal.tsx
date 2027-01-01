import { useState } from 'react';
import { ModalShell, SettingsGroup, SettingsSegmented, SettingsToggle } from '@launcher-kit/ui';
import { FolderSearch, Image, RefreshCw, Trash2 } from 'lucide-react';
import { rpc } from '../../bridge/client';
import type { ServerSummary } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';

export function ServerSettingsModal() {
  const servers = useLauncherStore((s) => s.servers);
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const updateServerSettings = useLauncherStore((s) => s.updateServerSettings);
  const refreshServers = useLauncherStore((s) => s.refreshServers);
  const pushToast = useLauncherStore((s) => s.pushToast);
  const closeModal = useLauncherStore((s) => s.closeModal);

  const server = servers.find((s) => s.serverId === selectedServerId);
  const [customArgs, setCustomArgs] = useState(server?.customLaunchArgs ?? '');
  const [udidOverride, setUdidOverride] = useState(server?.deviceUdidOverride ?? '');
  const [busy, setBusy] = useState(false);

  if (!server) return null;

  const showError = (err: unknown) =>
    pushToast('error', err instanceof Error ? err.message : String(err));

  const saveField = async (patch: Record<string, unknown>, msg?: string) => {
    setBusy(true);
    try {
      await updateServerSettings(server.serverId, patch);
      if (msg) pushToast('success', msg);
    } catch (err) {
      showError(err);
    } finally {
      setBusy(false);
    }
  };

  const pickGame = async () => {
    try {
      const updated = await rpc<ServerSummary | null>('servers.pickGamePath', { serverId: server.serverId });
      if (updated) {
        await refreshServers(false);
        pushToast('success', `已绑定${server.shortLabel}游戏目录。`);
      }
    } catch (err) {
      showError(err);
    }
  };

  const pickLauncher = async () => {
    try {
      const updated = await rpc<ServerSummary | null>('servers.pickLauncherPath', { serverId: server.serverId });
      if (updated) {
        await refreshServers(false);
        pushToast('success', `已绑定${server.shortLabel}官方启动器目录。`);
      }
    } catch (err) {
      showError(err);
    }
  };

  const pickMedia = async () => {
    try {
      const updated = await rpc<ServerSummary | null>('media.pickCustomBackground', { serverId: server.serverId });
      if (updated) {
        await refreshServers(false);
        pushToast('success', '已更新自定义背景。');
      }
    } catch (err) {
      showError(err);
    }
  };

  const displayVersion = server.hotfixVersion || server.packageVersion || '';
  const argsDirty = customArgs !== (server.customLaunchArgs ?? '');
  const udidDirty = udidOverride !== (server.deviceUdidOverride ?? '');

  return (
    <ModalShell
      title={`区服设置 — ${server.displayName}`}
      subtitle={displayVersion ? `v${displayVersion}` : '未检测版本'}
      widthClass="w-[680px]"
      onClose={closeModal}
      footer={
        <button
          type="button"
          onClick={closeModal}
          className="rounded-lg bg-white/10 px-4 py-1.5 text-xs font-medium text-white hover:bg-white/20"
        >
          关闭
        </button>
      }
    >
      <div className="flex flex-col gap-3.5 text-xs">
        {/* Paths */}
        <section className="flex flex-col gap-2">
          <div>
            <div className="mb-1 flex items-center justify-between text-zinc-300">
              <span className="font-semibold">游戏本体目录</span>
              <button
                type="button"
                onClick={() => void refreshServers(true)}
                className="flex items-center gap-1 text-[11px] text-zinc-400 hover:text-white"
              >
                <RefreshCw className="h-3 w-3" />
                <span>重新扫描</span>
              </button>
            </div>
            <div className="flex items-center gap-2">
              <div className="font-mono-tech flex-1 truncate rounded-lg border border-white/10 bg-black/35 px-3 py-1.5 text-zinc-200">
                {server.gameRootPath || '未绑定'}
              </div>
              <button
                type="button"
                onClick={() => void pickGame()}
                className="flex shrink-0 items-center gap-1.5 rounded-lg bg-white/[0.07] px-3 py-1.5 text-white transition hover:bg-white/14 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)]"
              >
                <FolderSearch className="h-3.5 w-3.5" />
                <span>选择目录</span>
              </button>
            </div>
          </div>

          <div>
            <div className="mb-1 font-semibold text-zinc-300">官方启动器目录</div>
            <div className="flex items-center gap-2">
              <div className="font-mono-tech flex-1 truncate rounded-lg border border-white/10 bg-black/35 px-3 py-1.5 text-zinc-200">
                {server.launcherRootPath || '未绑定'}
              </div>
              <button
                type="button"
                onClick={() => void pickLauncher()}
                className="flex shrink-0 items-center gap-1.5 rounded-lg bg-white/[0.07] px-3 py-1.5 text-white transition hover:bg-white/14 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)]"
              >
                <FolderSearch className="h-3.5 w-3.5" />
                <span>选择目录</span>
              </button>
            </div>
          </div>
        </section>

        {/* Launch mode, graphics API & account switch unified in a single SettingsGroup */}
        <SettingsGroup>
          <SettingsSegmented
            title="启动方式"
            value={server.launchMode}
            disabled={busy}
            options={[
              { value: 'direct', label: '直接启动' },
              { value: 'official', label: '通过官启启动' },
            ]}
            onChange={(value) => void saveField({ launchMode: value })}
          />
          <SettingsSegmented
            title="渲染接口"
            value={server.graphicsApi}
            disabled={busy}
            options={[
              { value: 'auto', label: '默认' },
              { value: 'dx11', label: 'DX11' },
              { value: 'dx12', label: 'DX12' },
            ]}
            onChange={(value) => void saveField({ graphicsApi: value })}
          />
          <SettingsToggle
            title="启动前自动应用账号"
            checked={server.accountSwitchEnabled}
            onChange={(checked) => void saveField({ accountSwitchEnabled: checked })}
          />
        </SettingsGroup>

        {/* Launch args & DeviceUDID */}
        <section className="grid grid-cols-2 gap-3">
          <div>
            <div className="mb-1 font-semibold text-zinc-300">额外启动参数</div>
            <div className="flex gap-1.5">
              <input
                type="text"
                value={customArgs}
                onChange={(e) => setCustomArgs(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' && argsDirty && !busy) {
                    void saveField({ customLaunchArgs: customArgs }, '已保存启动参数。');
                  }
                }}
                placeholder="例如：-windowed"
                className="font-mono-tech flex-1 rounded-lg border border-white/12 bg-black/35 px-3 py-1.5 text-white placeholder:text-zinc-400 outline-none focus:border-white/35"
              />
              <button
                type="button"
                disabled={busy || !argsDirty}
                onClick={() => void saveField({ customLaunchArgs: customArgs }, '已保存启动参数。')}
                className={`shrink-0 rounded-lg px-3 py-1.5 transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)] ${
                  argsDirty && !busy
                    ? 'font-semibold hover:brightness-110'
                    : 'cursor-not-allowed bg-white/[0.06] text-zinc-400'
                }`}
                style={
                  argsDirty && !busy
                    ? { backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }
                    : undefined
                }
              >
                保存
              </button>
            </div>
          </div>

          <div>
            <div className="mb-1 font-semibold text-zinc-300">设备标识（可选）</div>
            <div className="flex gap-1.5">
              <input
                type="text"
                value={udidOverride}
                onChange={(e) => setUdidOverride(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' && udidDirty && !busy) {
                    void saveField({ deviceUdidOverride: udidOverride }, '已保存设备标识。');
                  }
                }}
                placeholder="留空自动读取"
                className="font-mono-tech flex-1 rounded-lg border border-white/12 bg-black/35 px-3 py-1.5 text-white placeholder:text-zinc-400 outline-none focus:border-white/35"
              />
              <button
                type="button"
                disabled={busy || !udidDirty}
                onClick={() => void saveField({ deviceUdidOverride: udidOverride }, '已保存设备标识。')}
                className={`shrink-0 rounded-lg px-3 py-1.5 transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)] ${
                  udidDirty && !busy
                    ? 'font-semibold hover:brightness-110'
                    : 'cursor-not-allowed bg-white/[0.06] text-zinc-400'
                }`}
                style={
                  udidDirty && !busy
                    ? { backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }
                    : undefined
                }
              >
                保存
              </button>
            </div>
          </div>
        </section>

        {/* Custom background & cache maintenance */}
        <section className="flex flex-wrap items-center justify-between gap-2.5 pt-1">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => void pickMedia()}
              className="flex items-center gap-1.5 rounded-lg bg-white/[0.07] px-3 py-1.5 text-white transition hover:bg-white/14 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)]"
            >
              <Image className="h-3.5 w-3.5" />
              <span>自定义背景图片/视频</span>
            </button>
            {server.customMediaPath && (
              <button
                type="button"
                onClick={() =>
                  void rpc('media.clearCustomBackground', { serverId: server.serverId })
                    .then(() => refreshServers(false))
                    .then(() => pushToast('info', '已恢复官方默认背景。'))
                    .catch(showError)
                }
                className="rounded-lg bg-white/[0.06] px-3 py-1.5 text-zinc-300 transition hover:bg-white/12 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)]"
              >
                恢复默认背景
              </button>
            )}
          </div>

          <button
            type="button"
            disabled={server.isRunning || !server.isInstalled}
            onClick={() =>
              void rpc<{ removed: number }>('servers.clearWebCache', { serverId: server.serverId })
                .then((r) => pushToast('success', `已清理 ${r.removed} 个网页缓存目录`))
                .catch(showError)
            }
            className="flex items-center gap-1.5 rounded-lg bg-white/[0.06] px-3 py-1.5 text-zinc-300 transition hover:bg-white/12 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--accent)] disabled:opacity-40"
          >
            <Trash2 className="h-3.5 w-3.5" />
            <span>清理网页缓存</span>
          </button>
        </section>
      </div>
    </ModalShell>
  );
}
