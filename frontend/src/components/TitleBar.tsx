import { Clock, Minus, ShieldCheck, Users, X } from 'lucide-react';
import { rpc } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';
import { FrostLayer } from './StageFrost';

export function TitleBar() {
  const server = useLauncherStore((s) => s.servers.find((x) => x.serverId === s.selectedServerId));
  const accState = useLauncherStore((s) => s.accounts[s.selectedServerId]);
  const openModal = useLauncherStore((s) => s.openModal);

  const activeName =
    accState?.accounts.find((a) => a.isActiveNow)?.remark ||
    accState?.activeDetected?.nickname ||
    (accState?.activeDetected ? '已登录（未保存）' : '未登录');

  const displayVersion = server?.hotfixVersion || server?.packageVersion || '';

  return (
    <header
      className="relative z-20 flex h-14 shrink-0 items-center justify-between px-5"
      onPointerDown={(e) => {
        if ((e.target as HTMLElement).closest('button')) return;
        void rpc('window.drag');
      }}
    >
      {/* Left: Server title & version chip */}
      <div className="flex min-w-0 items-center gap-2.5">
        <h1 className="hg-text-shadow truncate text-[15px] font-bold tracking-wide text-white">
          {server?.displayName ?? 'Cinderella'}
        </h1>
        {displayVersion && (
          <span className="font-mono-tech rounded-full bg-black/40 px-2.5 py-0.5 text-[11px] text-zinc-200 ring-1 ring-white/12">
            v{displayVersion}
          </span>
        )}
        {server?.isInstalled && (
          <span
            className="flex items-center gap-1 rounded-full bg-black/40 px-2.5 py-0.5 text-[11px] ring-1 ring-white/12"
            style={{ color: 'var(--accent)' }}
          >
            <ShieldCheck className="h-3 w-3" />
            <span>{server.launchMode === 'direct' ? '直启模式' : '官方启动器'}</span>
          </span>
        )}
      </div>

      {/* Right: Account pill, playtime pill, window controls */}
      <div className="flex items-center gap-2">
        {server && (
          <>
            <button
              type="button"
              data-testid="title-account-pill"
              onClick={() => openModal('accounts')}
              className="hg-glass-btn relative flex h-9 items-center gap-2 rounded-full px-3.5 text-xs text-zinc-100 ring-1 ring-white/10"
              title="打开多账号管理"
            >
              <FrostLayer />
              <Users className="h-3.5 w-3.5" style={{ color: 'var(--accent)' }} />
              <span className="max-w-[130px] truncate">{activeName}</span>
              {accState && accState.cachedDetected.length > 0 && (
                <span className="font-mono-tech rounded-full bg-white/14 px-1.5 py-px text-[10px] text-amber-200">
                  +{accState.cachedDetected.length}
                </span>
              )}
            </button>

            <button
              type="button"
              data-testid="playtime-pill"
              onClick={() => openModal('playtime')}
              className="hg-glass-btn relative flex h-9 items-center gap-1.5 rounded-full px-3.5 text-xs text-zinc-100 ring-1 ring-white/10"
              title="查看游玩时长统计"
            >
              <FrostLayer />
              <Clock className="h-3.5 w-3.5 text-zinc-300" />
              <span className="font-mono-tech">{server.totalPlaytimeHours.toFixed(1)}h</span>
            </button>
          </>
        )}

        <div className="ml-1 flex items-center gap-1">
          <button
            type="button"
            aria-label="最小化"
            onClick={() => void rpc('window.minimize')}
            className="flex h-8 w-8 items-center justify-center rounded-full bg-black/30 text-zinc-200 transition hover:bg-white/15 hover:text-white"
          >
            <Minus className="h-4 w-4" />
          </button>
          <button
            type="button"
            aria-label="关闭"
            onClick={() => void rpc('window.close')}
            className="flex h-8 w-8 items-center justify-center rounded-full bg-black/30 text-zinc-200 transition hover:bg-red-500/80 hover:text-white"
          >
            <X className="h-4 w-4" />
          </button>
        </div>
      </div>
    </header>
  );
}
