import { useState } from 'react';
import { FolderSearch, Image, RefreshCw, Trash2 } from 'lucide-react';
import { rpc } from '../../bridge/client';
import type { ServerSummary } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { ModalShell } from './ModalShell';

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

  return (
    <ModalShell
      title={`区服设置 — ${server.displayName}`}
      subtitle={`版本：${server.hotfixVersion || server.packageVersion || '未检测'} · 区服标识：${server.gameRegion || '-'}`}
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
      <div className="flex flex-col gap-5 text-xs">
        {/* Paths */}
        <section className="flex flex-col gap-3">
          <div>
            <div className="mb-1.5 flex items-center justify-between text-zinc-300">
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
              <div className="font-mono-tech flex-1 truncate rounded-xl border border-white/10 bg-black/35 px-3 py-2 text-zinc-200">
                {server.gameRootPath || '未绑定'}
              </div>
              <button
                type="button"
                onClick={() => void pickGame()}
                className="flex items-center gap-1.5 rounded-xl border border-white/15 bg-white/8 px-3 py-2 text-white hover:bg-white/15"
              >
                <FolderSearch className="h-3.5 w-3.5" />
                <span>选择目录</span>
              </button>
            </div>
          </div>

          <div>
            <div className="mb-1.5 font-semibold text-zinc-300">官方启动器目录（用于直启常量提取与更新游戏）</div>
            <div className="flex items-center gap-2">
              <div className="font-mono-tech flex-1 truncate rounded-xl border border-white/10 bg-black/35 px-3 py-2 text-zinc-200">
                {server.launcherRootPath || '未绑定'}
              </div>
              <button
                type="button"
                onClick={() => void pickLauncher()}
                className="flex items-center gap-1.5 rounded-xl border border-white/15 bg-white/8 px-3 py-2 text-white hover:bg-white/15"
              >
                <FolderSearch className="h-3.5 w-3.5" />
                <span>选择目录</span>
              </button>
            </div>
          </div>
        </section>

        {/* Launch mode */}
        <section className="rounded-xl border border-white/10 bg-white/[0.03] p-3.5">
          <div className="mb-2.5 font-semibold text-white">启动方式</div>
          <div className="grid grid-cols-2 gap-2.5">
            {([
              ['direct', '免官方启动器直启', '动态读取官方启动器握手参数并通过共享内存直启 Shipping.exe'],
              ['official', '调用官方启动器启动', '先应用账号快照，再唤起官方 Launcher.exe（最稳妥）'],
            ] as const).map(([value, title, desc]) => {
              const active = server.launchMode === value;
              return (
                <button
                  key={value}
                  type="button"
                  disabled={busy}
                  onClick={() => void saveField({ launchMode: value })}
                  className={`rounded-xl border p-3 text-left transition ${
                    active ? 'border-[var(--accent)] bg-white/10' : 'border-white/10 bg-black/25 hover:bg-white/6'
                  }`}
                >
                  <div className="font-semibold text-white">{title}</div>
                  <div className="mt-1 text-[11px] leading-relaxed text-zinc-400">{desc}</div>
                </button>
              );
            })}
          </div>
        </section>

        {/* Graphics API & Account Switch */}
        <section className="grid grid-cols-2 gap-3">
          <div className="rounded-xl border border-white/10 bg-white/[0.03] p-3.5">
            <div className="mb-2 font-semibold text-white">渲染接口</div>
            <div className="flex gap-1.5">
              {(['auto', 'dx11', 'dx12'] as const).map((api) => (
                <button
                  key={api}
                  type="button"
                  disabled={busy}
                  onClick={() => void saveField({ graphicsApi: api })}
                  className={`flex-1 rounded-lg px-2 py-1.5 text-center font-mono-tech uppercase transition ${
                    server.graphicsApi === api
                      ? 'font-bold text-black'
                      : 'bg-black/35 text-zinc-300 hover:bg-white/10'
                  }`}
                  style={server.graphicsApi === api ? { backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' } : undefined}
                >
                  {api === 'auto' ? '默认' : api}
                </button>
              ))}
            </div>
          </div>

          <label className="flex cursor-pointer items-center justify-between rounded-xl border border-white/10 bg-white/[0.03] p-3.5">
            <div>
              <div className="font-semibold text-white">启动前自动应用账号</div>
              <div className="mt-0.5 text-[11px] text-zinc-400">关闭后仅手动管理快照</div>
            </div>
            <input
              type="checkbox"
              checked={server.accountSwitchEnabled}
              onChange={(e) => void saveField({ accountSwitchEnabled: e.target.checked })}
              className="h-4 w-4 accent-[var(--accent)]"
            />
          </label>
        </section>

        {/* Launch args & DeviceUDID */}
        <section className="grid grid-cols-2 gap-3">
          <div>
            <div className="mb-1.5 font-semibold text-zinc-300">额外启动参数</div>
            <div className="flex gap-1.5">
              <input
                type="text"
                value={customArgs}
                onChange={(e) => setCustomArgs(e.target.value)}
                placeholder="例如：-windowed"
                className="font-mono-tech flex-1 rounded-xl border border-white/12 bg-black/35 px-3 py-2 text-white outline-none focus:border-white/35"
              />
              <button
                type="button"
                disabled={busy}
                onClick={() => void saveField({ customLaunchArgs: customArgs }, '已保存启动参数。')}
                className="rounded-xl bg-white/10 px-3 py-2 text-white hover:bg-white/20"
              >
                保存
              </button>
            </div>
          </div>

          <div>
            <div className="mb-1.5 font-semibold text-zinc-300">DeviceUDID 覆盖（留空读取注册表）</div>
            <div className="flex gap-1.5">
              <input
                type="text"
                value={udidOverride}
                onChange={(e) => setUdidOverride(e.target.value)}
                placeholder="默认自动读取官方注册表"
                className="font-mono-tech flex-1 rounded-xl border border-white/12 bg-black/35 px-3 py-2 text-white outline-none focus:border-white/35"
              />
              <button
                type="button"
                disabled={busy}
                onClick={() => void saveField({ deviceUdidOverride: udidOverride }, '已保存 DeviceUDID 设置。')}
                className="rounded-xl bg-white/10 px-3 py-2 text-white hover:bg-white/20"
              >
                保存
              </button>
            </div>
          </div>
        </section>

        {/* Custom background & cache maintenance */}
        <section className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/10 bg-white/[0.03] p-3.5">
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => void pickMedia()}
              className="flex items-center gap-1.5 rounded-xl border border-white/15 bg-white/8 px-3 py-2 text-white hover:bg-white/15"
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
                className="rounded-xl border border-white/12 px-3 py-2 text-zinc-300 hover:bg-white/10"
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
                .then((r) => pushToast('success', `已清理 ${r.removed} 个网页缓存目录（不影响账号快照）。`))
                .catch(showError)
            }
            className="flex items-center gap-1.5 rounded-xl border border-white/12 px-3 py-2 text-zinc-300 hover:bg-white/10 disabled:opacity-40"
          >
            <Trash2 className="h-3.5 w-3.5" />
            <span>清理 webcache</span>
          </button>
        </section>
      </div>
    </ModalShell>
  );
}
