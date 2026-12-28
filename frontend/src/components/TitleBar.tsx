import { PlaytimePill, UpdateAvailablePill } from '@launcher-kit/ui';
import { useState } from 'react';
import { HardDrive, Minus, RefreshCw, Settings, X } from 'lucide-react';
import { rpc } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';

export function TitleBar() {
  const server = useLauncherStore((s) => s.servers.find((x) => x.serverId === s.selectedServerId));
  const refreshServers = useLauncherStore((s) => s.refreshServers);
  const loadTemplate = useLauncherStore((s) => s.loadTemplate);
  const loadAccounts = useLauncherStore((s) => s.loadAccounts);
  const openModal = useLauncherStore((s) => s.openModal);
  const availableUpdate = useLauncherStore((s) => s.availableUpdate);
  const pushToast = useLauncherStore((s) => s.pushToast);

  const [refreshing, setRefreshing] = useState(false);

  const isGlobal = server?.serverId === 'global';
  const badgeLabel =
    server?.shortLabel ||
    (isGlobal ? '国际服' : server?.serverId === 'bilibili' ? 'B服' : '官服');
  const gameTitle = isGlobal ? 'Silver Palace' : '白银之城';
  const displayVersion = server?.hotfixVersion || server?.packageVersion || '';

  const handleRefresh = async () => {
    if (!server || refreshing) return;
    setRefreshing(true);
    try {
      await Promise.allSettled([
        refreshServers(true),
        loadTemplate(server.serverId),
        loadAccounts(server.serverId),
        new Promise((r) => setTimeout(r, 420)),
      ]);
    } catch (err) {
      pushToast('error', err instanceof Error ? err.message : '刷新失败');
    } finally {
      setRefreshing(false);
    }
  };

  return (
    <header className="pointer-events-none absolute inset-x-0 top-0 z-30 flex h-[60px] items-center justify-between gap-3 px-5">
      {/* Left: compact server/version pill matching TalosLauncher GameInfoHud */}
      <div className="pointer-events-auto min-w-0">
        {server && (
          <div className="hg-glass relative z-10 flex h-9 items-center gap-2 rounded-full px-3 text-xs text-zinc-100">
            <span
              className="shrink-0 rounded-full px-2.5 py-0.5 text-[11px] font-bold tracking-wide shadow"
              style={{
                backgroundColor: 'var(--accent)',
                color: 'var(--accent-fg)',
              }}
            >
              {badgeLabel}
            </span>

            <span className="min-w-0 max-w-[200px] truncate font-semibold text-white" title={server.displayName}>
              {gameTitle}
            </span>

            {displayVersion ? (
              <span className="truncate font-mono-tech text-[11px] text-zinc-200">
                v{displayVersion}
              </span>
            ) : !server.isInstalled ? (
              <button
                type="button"
                onClick={() => openModal('serverSettings')}
                className="flex shrink-0 items-center gap-1 whitespace-nowrap rounded-full bg-amber-400/20 px-2 py-0.5 text-[11px] text-amber-200 transition hover:bg-amber-400/30"
                title="点击绑定游戏目录"
              >
                <HardDrive className="h-3 w-3" />
                <span>未绑定目录</span>
              </button>
            ) : null}

            {server.isInstalled && (
              <span
                className="shrink-0 rounded-full bg-white/[0.08] px-2 py-0.5 text-[11px] text-zinc-200"
                title={server.launchMode === 'direct' ? '通过共享内存直启协议启动' : '唤起官方启动器启动'}
              >
                {server.launchMode === 'direct' ? '直启' : '官启'}
              </span>
            )}

            <button
              type="button"
              disabled={refreshing}
              onClick={() => void handleRefresh()}
              className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full text-zinc-200 transition hover:bg-white/16 hover:text-white disabled:opacity-60"
              title="重新扫描客户端并刷新公告与账号状态"
            >
              <RefreshCw className={`h-3.5 w-3.5 ${refreshing ? 'animate-spin' : ''}`} />
            </button>
          </div>
        )}
      </div>

      {/* Draggable center region */}
      <div
        className="pointer-events-auto h-full min-w-12 flex-1 cursor-default"
        onMouseDown={(e) => {
          if (e.button === 0) void rpc('window.drag');
        }}
      />

      {/* Right: update pill, playtime pill and 3 equal-level circular buttons */}
      <div className="pointer-events-auto flex shrink-0 items-center gap-2">
        {availableUpdate?.available && availableUpdate.latestVersion && (
          <UpdateAvailablePill
            version={availableUpdate.latestVersion}
            onClick={() => openModal('globalSettings', 'about')}
          />
        )}

        {server && (
          <PlaytimePill
            weekHours={server.weekPlaytimeHours}
            totalHours={server.totalPlaytimeHours}
            title="查看游玩时长统计"
            onClick={() => openModal('playtime')}
          />
        )}

        <button
          type="button"
          data-testid="title-settings-btn"
          onClick={() => openModal('globalSettings', 'general')}
          className="hg-glass-btn flex h-9 w-9 items-center justify-center rounded-full text-zinc-100 shadow-lg"
          title="全局设置"
        >
          <Settings className="h-4 w-4" />
        </button>

        <button
          type="button"
          aria-label="最小化"
          onClick={() => void rpc('window.minimize')}
          className="hg-glass-btn flex h-9 w-9 items-center justify-center rounded-full text-zinc-100 shadow-lg"
          title="最小化"
        >
          <Minus className="h-4 w-4" />
        </button>

        <button
          type="button"
          aria-label="关闭"
          onClick={() => void rpc('window.close')}
          className="hg-glass-btn flex h-9 w-9 items-center justify-center rounded-full text-zinc-100 shadow-lg hover:!bg-red-500/85 hover:text-white"
          title="关闭"
        >
          <X className="h-4 w-4" />
        </button>
      </div>
    </header>
  );
}
