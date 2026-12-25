import { useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { ExternalLink, FolderOpen, Play, Settings, Settings2, Users } from 'lucide-react';
import { rpc } from '../bridge/client';
import type { ServerId } from '../bridge/types';
import { useLauncherStore } from '../store/useLauncherStore';
import { CinderellaAvatar, ServerBadgeIcon } from './CinderellaAvatar';

interface ContextMenuState {
  serverId: ServerId;
  x: number;
  y: number;
}

export function GameSidebar() {
  const servers = useLauncherStore((s) => s.servers);
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const selectServer = useLauncherStore((s) => s.selectServer);
  const launchServer = useLauncherStore((s) => s.launchServer);
  const openOfficialLauncher = useLauncherStore((s) => s.openOfficialLauncher);
  const openModal = useLauncherStore((s) => s.openModal);
  const appInfo = useLauncherStore((s) => s.appInfo);
  const [menu, setMenu] = useState<ContextMenuState | null>(null);

  useEffect(() => {
    if (!menu) return;
    const close = () => setMenu(null);
    window.addEventListener('pointerdown', close);
    window.addEventListener('keydown', close);
    return () => {
      window.removeEventListener('pointerdown', close);
      window.removeEventListener('keydown', close);
    };
  }, [menu]);

  const versionLabel = appInfo?.version ?? __CINDERELLA_VERSION__;

  return (
    <aside className="flex h-full w-[94px] flex-col items-center justify-between py-4 text-zinc-200">
      <div className="flex flex-col items-center gap-5">
        {/* Emblem + Version */}
        <div className="flex flex-col items-center gap-1.5" title="Cinderella · 白银之城启动器">
          <CinderellaAvatar className="h-12 w-12" />
          <span className="font-mono-tech text-[10px] tracking-wider text-zinc-400">
            v{versionLabel}
          </span>
        </div>

        <div className="h-px w-10 bg-white/10" />

        {/* Server Switcher */}
        <div className="flex flex-col items-center gap-3.5">
          {servers.map((server) => {
            const active = server.serverId === selectedServerId;
            return (
              <button
                key={server.serverId}
                type="button"
                data-testid={`server-btn-${server.serverId}`}
                onClick={() => void selectServer(server.serverId)}
                onContextMenu={(e) => {
                  e.preventDefault();
                  void selectServer(server.serverId);
                  setMenu({
                    serverId: server.serverId,
                    x: Math.min(e.clientX + 6, 1280 - 208),
                    y: Math.min(e.clientY, 740 - 240),
                  });
                }}
                className="group relative flex flex-col items-center gap-1.5 rounded-2xl px-2 py-1.5 transition hover:bg-white/6"
                title={server.displayName}
              >
                {active && (
                  <span
                    className="absolute -left-[9px] top-1/2 h-6 w-[3px] -translate-y-1/2 rounded-full"
                    style={{ backgroundColor: 'var(--accent)' }}
                  />
                )}
                <div className="relative">
                  <ServerBadgeIcon serverId={server.serverId} active={active} />
                  {server.isRunning && (
                    <span className="absolute -left-0.5 -top-0.5 h-2.5 w-2.5 rounded-full bg-emerald-400 ring-2 ring-[#18171A]" />
                  )}
                  {!server.isInstalled && (
                    <span className="absolute -left-0.5 -top-0.5 h-2.5 w-2.5 rounded-full bg-amber-400/90 ring-2 ring-[#18171A]" />
                  )}
                </div>
                <span className={`text-[11px] font-medium ${active ? 'text-white' : 'text-zinc-400 group-hover:text-zinc-200'}`}>
                  {server.shortLabel}
                </span>
              </button>
            );
          })}
        </div>
      </div>

      {/* Bottom Global Settings */}
      <button
        type="button"
        data-testid="sidebar-settings-btn"
        onClick={() => openModal('globalSettings', 'general')}
        className="flex h-11 w-11 items-center justify-center rounded-xl text-zinc-400 transition hover:bg-white/10 hover:text-white"
        title="全局设置"
      >
        <Settings className="h-5 w-5" />
      </button>

      {menu && createPortal(
        <div
          data-testid="sidebar-context-menu"
          onPointerDown={(e) => e.stopPropagation()}
          className="hg-popover fixed z-[80] w-48 rounded-xl p-1.5 text-xs text-zinc-200"
          style={{ left: Math.max(122, menu.x), top: Math.max(20, menu.y) }}
        >
          <button
            type="button"
            onClick={() => {
              const id = menu.serverId;
              setMenu(null);
              void launchServer(id);
            }}
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 hover:bg-white/10"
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
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 hover:bg-white/10"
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
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 hover:bg-white/10"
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
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 hover:bg-white/10"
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
            className="flex w-full items-center gap-2 rounded-lg px-2.5 py-2 hover:bg-white/10"
          >
            <FolderOpen className="h-3.5 w-3.5 text-zinc-300" />
            <span>打开游戏目录</span>
          </button>
        </div>,
        document.body,
      )}
    </aside>
  );
}
