import { useEffect, useMemo, useState } from 'react';
import {
  BarChart3,
  ChevronDown,
  ExternalLink,
  FolderOpen,
  Loader2,
  Menu,
  RefreshCw,
  Settings2,
  Square,
  Users,
} from 'lucide-react';
import { rpc } from '../bridge/client';
import { resolveEffectiveAccountId, useLauncherStore } from '../store/useLauncherStore';
import { FrostLayer, formatChannelName } from '@launcher-kit/ui';

export function LaunchCommandBar() {
  const servers = useLauncherStore((s) => s.servers);
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const accounts = useLauncherStore((s) => s.accounts);
  const selectedAccountIds = useLauncherStore((s) => s.selectedAccountIds);
  const setSelectedAccountId = useLauncherStore((s) => s.setSelectedAccountId);
  const launchBusy = useLauncherStore((s) => s.launchBusy);
  const stopBusy = useLauncherStore((s) => s.stopBusy);
  const launchServer = useLauncherStore((s) => s.launchServer);
  const stopServer = useLauncherStore((s) => s.stopServer);
  const refreshServers = useLauncherStore((s) => s.refreshServers);
  const openOfficialLauncher = useLauncherStore((s) => s.openOfficialLauncher);
  const openModal = useLauncherStore((s) => s.openModal);

  const [accountOpen, setAccountOpen] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);

  useEffect(() => {
    setAccountOpen(false);
    setMenuOpen(false);
  }, [selectedServerId]);

  const server = servers.find((s) => s.serverId === selectedServerId);
  const accState = accounts[selectedServerId];

  const usableAccounts = useMemo(
    () => (accState?.accounts ?? []).filter((a) => a.enabled && a.hasSnapshot),
    [accState],
  );
  const resolvedAccountId = resolveEffectiveAccountId(accState, selectedAccountIds[selectedServerId]);
  const selectedAccount = usableAccounts.find((a) => a.id === resolvedAccountId);

  if (!server) return null;

  const isLaunching = Boolean(launchBusy[server.serverId]);
  const isStopping = Boolean(stopBusy[server.serverId]);
  const isRunning = server.isRunning;
  const cachedCount = accState?.cachedDetected.length ?? 0;

  const handlePrimaryClick = () => {
    if (isLaunching || isStopping) return;
    if (isRunning) {
      void stopServer(server.serverId);
      return;
    }
    if (!server.isInstalled) {
      openModal('serverSettings');
      return;
    }
    void launchServer(server.serverId);
  };

  const renderPrimaryContent = () => {
    if (isLaunching || isStopping) {
      return (
        <>
          <Loader2 className="h-5 w-5 animate-spin" />
          <span>{isStopping ? '正在停止...' : '启动处理中...'}</span>
        </>
      );
    }
    if (isRunning) {
      return (
        <>
          <Square className="h-5 w-5" />
          <span>停止游戏</span>
        </>
      );
    }
    if (!server.isInstalled) {
      return (
        <>
          <FolderOpen className="h-5 w-5" />
          <span>绑定目录启动</span>
        </>
      );
    }
    return (
      <>
        <OutlinedCirclePlayIcon />
        <span>开始游戏</span>
      </>
    );
  };

  const pillBg = isRunning || isStopping ? '#B91C1C' : 'var(--accent)';
  const pillFg = isRunning || isStopping ? '#FFFFFF' : 'var(--accent-fg)';

  const switcherLabel =
    selectedAccount?.remark ||
    accState?.activeDetected?.nickname ||
    (accState?.activeDetected ? '已登录（未保存）' : '暂无可切换账号');

  return (
    <div className="relative z-20 flex flex-col items-end gap-2.5">
      <div className="flex items-center gap-2.5">
        {server.accountSwitchEnabled && (
          <div className="relative flex items-center gap-2">
            <div className="relative shrink-0">
              <button
                type="button"
                onClick={() => openModal('accounts')}
                title={cachedCount > 0 ? `管理账号快照（发现 ${cachedCount} 个待导入缓存）` : '管理账号快照'}
                className="hg-glass-btn relative flex h-11 w-11 items-center justify-center rounded-full text-zinc-100 shadow-lg"
              >
                <Users className="h-[18px] w-[18px]" />
              </button>
              {cachedCount > 0 && (
                <span className="pointer-events-none font-mono-tech absolute -right-1 -top-1 z-10 flex h-4 min-w-4 items-center justify-center rounded-full bg-[#2B2316] px-1 text-[11px] font-semibold leading-none text-amber-200 ring-1 ring-amber-400/50">
                  +{cachedCount}
                </span>
              )}
            </div>

            <div className="relative">
              <button
                type="button"
                data-testid="account-switcher-btn"
                data-selected-account-id={resolvedAccountId}
                onClick={() => {
                  setMenuOpen(false);
                  setAccountOpen((o) => !o);
                }}
                className="hg-glass-btn flex h-11 min-w-[126px] max-w-[172px] items-center justify-between gap-2 rounded-full px-4 text-xs text-white shadow-lg"
              >
                <span className="truncate">{switcherLabel}</span>
                <ChevronDown className="h-3.5 w-3.5 shrink-0 text-zinc-300" />
              </button>

              {accountOpen && (
                <>
                  <div className="fixed inset-0 z-30" onClick={() => setAccountOpen(false)} />
                  <div className="hg-popover absolute bottom-full left-0 z-40 mb-2 w-60 rounded-[14px] p-1.5">
                    <FrostLayer />
                    {usableAccounts.length === 0 ? (
                      <button
                        type="button"
                        onClick={() => {
                          setAccountOpen(false);
                          openModal('accounts');
                        }}
                        className="w-full rounded-lg px-3 py-2 text-left text-xs text-zinc-300 hover:bg-white/10"
                      >
                        暂无可切换账号，点击管理
                      </button>
                    ) : (
                      usableAccounts.map((acc) => {
                        const active = acc.id === resolvedAccountId;
                        return (
                          <button
                            key={acc.id}
                            type="button"
                            data-testid={`account-option-${acc.id}`}
                            onClick={() => {
                              setSelectedAccountId(server.serverId, acc.id);
                              setAccountOpen(false);
                            }}
                            className={`flex w-full items-center justify-between rounded-lg px-3 py-2 text-left text-xs transition ${
                              active ? 'bg-white/12 font-semibold text-white' : 'text-zinc-300 hover:bg-white/8'
                            }`}
                          >
                            <div className="min-w-0">
                              <div className="truncate">{acc.remark}</div>
                              <div className="truncate text-[10px] font-normal text-zinc-400">
                                {acc.nickname || '未读取昵称'} · {formatChannelName(acc.channelName)}
                              </div>
                            </div>
                            {acc.isActiveNow && (
                              <span className="ml-2 shrink-0 text-[10px]" style={{ color: 'var(--accent)' }}>
                                当前
                              </span>
                            )}
                          </button>
                        );
                      })
                    )}
                    <div className="my-1 h-px bg-white/10" />
                    <button
                      type="button"
                      onClick={() => {
                        setAccountOpen(false);
                        openModal('accounts');
                      }}
                      className="flex w-full items-center justify-center gap-1.5 rounded-lg py-1.5 text-xs font-medium transition hover:bg-white/10"
                      style={{ color: 'var(--accent)' }}
                    >
                      <Users className="h-3.5 w-3.5" />
                      <span>管理账号快照</span>
                    </button>
                  </div>
                </>
              )}
            </div>
          </div>
        )}

        {/* Signature TalosLauncher 2-in-1 Start Pill + Embedded Menu Circle */}
        <div
          className="relative flex h-[56px] min-w-[238px] items-center rounded-full p-[5px] transition-shadow"
          style={{
            backgroundColor: pillBg,
            color: pillFg,
            boxShadow: '0 10px 28px var(--accent-glow)',
          }}
        >
          <button
            type="button"
            data-testid="launch-primary-btn"
            disabled={isLaunching || isStopping}
            onClick={handlePrimaryClick}
            className="flex h-full flex-1 items-center justify-center gap-2.5 rounded-l-full pl-3.5 pr-2 text-[16px] font-bold tracking-wide whitespace-nowrap transition hover:brightness-105 active:scale-[0.985] disabled:cursor-not-allowed disabled:opacity-65"
          >
            {renderPrimaryContent()}
          </button>

          <div className="relative shrink-0">
            <button
              type="button"
              data-testid="launch-menu-btn"
              onClick={() => {
                setAccountOpen(false);
                setMenuOpen((o) => !o);
              }}
              title="更多操作"
              className="flex h-[46px] w-[46px] items-center justify-center rounded-full bg-[#1C1C14]/80 text-white transition hover:bg-[#1C1C14]/92 active:scale-95"
            >
              <Menu className="h-5 w-5" />
            </button>

            {menuOpen && (
              <>
                <div className="fixed inset-0 z-30" onClick={() => setMenuOpen(false)} />
                <div className="hg-popover absolute bottom-full right-0 z-40 mb-3 w-52 rounded-[14px] p-1.5">
                  <FrostLayer />
                  <button
                    type="button"
                    onClick={() => {
                      setMenuOpen(false);
                      void openOfficialLauncher(server.serverId);
                    }}
                    className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-left text-xs text-zinc-200 transition hover:bg-white/10"
                  >
                    <ExternalLink className="h-4 w-4 text-zinc-400" />
                    <span>唤起官方启动器</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setMenuOpen(false);
                      openModal('accounts');
                    }}
                    className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-left text-xs text-zinc-200 transition hover:bg-white/10"
                  >
                    <Users className="h-4 w-4 text-zinc-400" />
                    <span>多账号管理</span>
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setMenuOpen(false);
                      openModal('serverSettings');
                    }}
                    className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-left text-xs text-zinc-200 transition hover:bg-white/10"
                  >
                    <Settings2 className="h-4 w-4 text-zinc-400" />
                    <span>区服设置与目录</span>
                  </button>
                  <button
                    type="button"
                    data-testid="playtime-menu"
                    onClick={() => {
                      setMenuOpen(false);
                      openModal('playtime');
                    }}
                    className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-left text-xs text-zinc-200 transition hover:bg-white/10"
                  >
                    <BarChart3 className="h-4 w-4 text-zinc-400" />
                    <span>游戏时长统计</span>
                  </button>
                  <div className="my-1 h-px bg-white/10" />
                  {server.gameRootPath && (
                    <button
                      type="button"
                      onClick={() => {
                        setMenuOpen(false);
                        void rpc('servers.openFolder', { serverId: server.serverId, kind: 'game' });
                      }}
                      className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-left text-xs text-zinc-200 transition hover:bg-white/10"
                    >
                      <FolderOpen className="h-4 w-4 text-zinc-400" />
                      <span>打开游戏目录</span>
                    </button>
                  )}
                  <button
                    type="button"
                    onClick={() => {
                      setMenuOpen(false);
                      void refreshServers(true);
                    }}
                    className="flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-left text-xs text-zinc-200 transition hover:bg-white/10"
                  >
                    <RefreshCw className="h-4 w-4 text-zinc-400" />
                    <span>重新扫描本机客户端</span>
                  </button>
                </div>
              </>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}

function OutlinedCirclePlayIcon() {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      className="h-[22px] w-[22px] shrink-0"
      aria-hidden="true"
    >
      <circle cx="12" cy="12" r="9.5" stroke="currentColor" strokeWidth="2.1" />
      <polygon points="10.2,8.4 16.2,12 10.2,15.6" fill="currentColor" />
    </svg>
  );
}
