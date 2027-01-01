import { useLayoutEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { FrostLayer, SidebarBottomButton } from '@launcher-kit/ui';
import { ExternalLink, FolderOpen, Play, Settings2, Users } from 'lucide-react';
import { isWebView2, rpc } from '../bridge/client';
import type { ServerId } from '../bridge/types';
import { useLauncherStore } from '../store/useLauncherStore';
import { CinderellaAvatar, ServerGameIcon } from './CinderellaAvatar';

interface ContextMenuState {
  serverId: ServerId;
  y: number;
}

export function GameSidebar() {
  const servers = useLauncherStore((s) => s.servers);
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const selectServer = useLauncherStore((s) => s.selectServer);
  const launchServer = useLauncherStore((s) => s.launchServer);
  const openOfficialLauncher = useLauncherStore((s) => s.openOfficialLauncher);
  const openModal = useLauncherStore((s) => s.openModal);
  const covered = useLauncherStore((s) => Boolean(s.modal));
  const appInfo = useLauncherStore((s) => s.appInfo);
  const [menu, setMenu] = useState<ContextMenuState | null>(null);

  useLayoutEffect(() => {
    if (covered) setMenu(null);
  }, [covered]);

  const versionLabel = appInfo?.version ?? __CINDERELLA_VERSION__;

  return (
    <>
      {/* Left Independent Island: 94px locked with MainWindow ApplyIslandClip() */}
      <aside className="relative z-20 flex h-full w-[94px] shrink-0 flex-col items-center py-4">
        {/* Top Cinderella squircle emblem (drag handle) */}
        <div
          className="relative flex w-full cursor-default items-center justify-center pb-2"
          title={`Cinderella v${versionLabel}${appInfo?.isElevated ? ' (管理员)' : ''}`}
          onMouseDown={(e) => {
            if (e.button === 0) void rpc('window.drag');
          }}
        >
          <div data-testid="sidebar-app-icon" className="h-[64px] w-[64px]">
            <CinderellaAvatar className="h-[64px] w-[64px]" />
          </div>
          {appInfo?.isElevated && (
            <span
              className="absolute right-2.5 top-0.5 h-2 w-2 rounded-full bg-emerald-400 shadow-[0_0_6px_#34d399]"
              title="管理员权限运行中"
            />
          )}
        </div>

        {/* Center Server Switcher */}
        <div className="flex w-full flex-1 flex-col items-center justify-center gap-3 overflow-y-auto px-2 py-2">
          {servers.map((server) => {
            const active = server.serverId === selectedServerId;
            const microTag =
              server.serverId === 'global'
                ? '国际'
                : server.serverId === 'bilibili'
                  ? 'B服'
                  : '官服';

            return (
              <div key={server.serverId} className="relative flex w-full justify-center">
                <button
                  type="button"
                  draggable={false}
                  data-testid={`server-btn-${server.serverId}`}
                  onClick={() => void selectServer(server.serverId)}
                  onContextMenu={(e) => {
                    e.preventDefault();
                    void selectServer(server.serverId);
                    setMenu({
                      serverId: server.serverId,
                      y: e.clientY,
                    });
                  }}
                  title={server.displayName}
                  className={`group relative flex h-[60px] w-[60px] select-none flex-col items-center justify-center rounded-[14px] transition-all ${
                    active ? 'bg-white/20 shadow-lg' : 'bg-white/[0.08] hover:bg-white/16'
                  }`}
                  style={
                    active
                      ? { boxShadow: '0 0 0 2px var(--accent), 0 6px 18px rgba(0,0,0,0.28)' }
                      : undefined
                  }
                >
                  <ServerGameIcon alt={server.displayName} />

                  <span
                    className={`absolute -bottom-1 right-0 rounded-full px-1.5 py-px font-mono-tech text-[11px] font-bold leading-none shadow ${
                      active
                        ? ''
                        : server.serverId === 'bilibili'
                          ? 'bg-[#22232A]/95 text-pink-200'
                          : server.serverId === 'global'
                            ? 'bg-[#22232A]/95 text-amber-200'
                            : 'bg-[#22232A]/95 text-zinc-200'
                    }`}
                    style={
                      active
                        ? { backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }
                        : undefined
                    }
                  >
                    {microTag}
                  </span>

                  {server.isRunning && (
                    <span
                      className="absolute right-0.5 top-0.5 h-2 w-2 rounded-full bg-emerald-400 shadow-[0_0_8px_#34d399]"
                      title="运行中"
                    />
                  )}
                  {!server.isRunning && !server.isInstalled && (
                    <span
                      className="absolute right-0.5 top-0.5 h-2 w-2 rounded-full bg-amber-400 shadow"
                      title="尚未绑定安装目录"
                    />
                  )}
                </button>
              </div>
            );
          })}
        </div>

        {/* Bottom unified 4-square button matching TalosLauncher */}
        <SidebarBottomButton
          testId="sidebar-manage-servers"
          title="区服设置与目录"
          onClick={() => openModal('serverSettings')}
        />
      </aside>

      {menu &&
        typeof document !== 'undefined' &&
        createPortal(
          <div
            className="fixed inset-0 z-[180]"
            onClick={() => setMenu(null)}
            onContextMenu={(e) => {
              e.preventDefault();
              setMenu(null);
            }}
          >
            <div
              data-testid="sidebar-context-menu"
              className="hg-popover fixed min-w-[168px] rounded-[14px] border border-white/10 p-1.5 text-xs text-zinc-200"
              style={{
                left: isWebView2() ? 122 : 134,
                top: Math.min(Math.max(menu.y, 20), 540),
              }}
              onClick={(e) => e.stopPropagation()}
            >
              <FrostLayer />
              <button
                type="button"
                onClick={() => {
                  const id = menu.serverId;
                  setMenu(null);
                  void launchServer(id);
                }}
                className="flex w-full items-center gap-2 rounded-[8px] px-2.5 py-1.5 text-left transition hover:bg-white/10"
              >
                <Play className="h-3.5 w-3.5 text-zinc-300" />
                <span>直接启动游戏</span>
              </button>
              <button
                type="button"
                onClick={() => {
                  const id = menu.serverId;
                  setMenu(null);
                  void openOfficialLauncher(id);
                }}
                className="flex w-full items-center gap-2 rounded-[8px] px-2.5 py-1.5 text-left transition hover:bg-white/10"
              >
                <ExternalLink className="h-3.5 w-3.5 text-zinc-300" />
                <span>唤起官方启动器</span>
              </button>
              <button
                type="button"
                onClick={() => {
                  setMenu(null);
                  openModal('accounts');
                }}
                className="flex w-full items-center gap-2 rounded-[8px] px-2.5 py-1.5 text-left transition hover:bg-white/10"
              >
                <Users className="h-3.5 w-3.5 text-zinc-300" />
                <span>多账号管理</span>
              </button>
              <button
                type="button"
                onClick={() => {
                  setMenu(null);
                  openModal('serverSettings');
                }}
                className="flex w-full items-center gap-2 rounded-[8px] px-2.5 py-1.5 text-left transition hover:bg-white/10"
              >
                <Settings2 className="h-3.5 w-3.5 text-zinc-300" />
                <span>区服设置</span>
              </button>
              <div className="my-1 h-px bg-white/10" />
              <button
                type="button"
                onClick={() => {
                  const id = menu.serverId;
                  setMenu(null);
                  void rpc('servers.openFolder', { serverId: id, kind: 'game' });
                }}
                className="flex w-full items-center gap-2 rounded-[8px] px-2.5 py-1.5 text-left transition hover:bg-white/10"
              >
                <FolderOpen className="h-3.5 w-3.5 text-zinc-300" />
                <span>打开游戏目录</span>
              </button>
            </div>
          </div>,
          document.body,
        )}
    </>
  );
}
