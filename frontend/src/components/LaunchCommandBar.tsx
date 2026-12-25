import { useEffect, useMemo, useState } from 'react';
import {
  BarChart3,
  ChevronDown,
  ExternalLink,
  FolderOpen,
  Loader2,
  Menu,
  Play,
  RefreshCw,
  Settings2,
  Square,
  Users,
} from 'lucide-react';
import { rpc } from '../bridge/client';
import { resolveEffectiveAccountId, useLauncherStore } from '../store/useLauncherStore';
import { formatChannelName } from '../utils/format';
import { FrostLayer } from './StageFrost';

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

  return (
    <div className="relative flex flex-col items-end gap-2.5">
      {/* Account Quick-Switcher Pill */}
      {server.accountSwitchEnabled && (
        <div className="relative">
          <button
            type="button"
            data-testid="account-switcher-btn"
            onClick={() => {
              setMenuOpen(false);
              setAccountOpen((v) => !v);
            }}
            className="hg-glass-btn relative flex h-9 items-center gap-2 rounded-full px-3.5 text-xs text-zinc-100 ring-1 ring-white/12"
          >
            <FrostLayer />
            <Users className="h-3.5 w-3.5" style={{ color: 'var(--accent)' }} />
            <span className="max-w-[160px] truncate">
              {selectedAccount
                ? `${selectedAccount.remark}${selectedAccount.channelName ? ` · ${formatChannelName(selectedAccount.channelName)}` : ''}`
                : accState?.activeDetected
                  ? `当前：${accState.activeDetected.nickname || '未保存账号'}`
                  : '选择或添加账号'}
            </span>
            <ChevronDown className="h-3.5 w-3.5 text-zinc-400" />
          </button>

          {accountOpen && (
            <div className="hg-popover absolute bottom-11 right-0 z-30 w-64 rounded-2xl p-1.5 text-xs text-zinc-200">
              <div className="px-2.5 py-1.5 text-[11px] font-medium text-zinc-400">
                启动前自动应用账号快照
              </div>
              {usableAccounts.length === 0 ? (
                <div className="px-2.5 py-3 text-center text-[11px] text-zinc-400">
                  暂无已保存快照，点击下方管理账号导入。
                </div>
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
                      className={`flex w-full items-center justify-between rounded-xl px-2.5 py-2 text-left transition ${
                        active ? 'bg-white/12 text-white' : 'hover:bg-white/8'
                      }`}
                    >
                      <div className="min-w-0">
                        <div className="truncate font-medium">{acc.remark}</div>
                        <div className="truncate text-[10px] text-zinc-400">
                          {acc.nickname || '未读取昵称'} · {formatChannelName(acc.channelName)}
                        </div>
                      </div>
                      {acc.isActiveNow && (
                        <span className="shrink-0 rounded bg-emerald-500/20 px-1.5 py-0.5 text-[10px] text-emerald-300">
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
                className="flex w-full items-center justify-center gap-1.5 rounded-xl py-2 font-medium transition hover:bg-white/10"
                style={{ color: 'var(--accent)' }}
              >
                <Users className="h-3.5 w-3.5" />
                <span>打开多账号管理</span>
              </button>
            </div>
          )}
        </div>
      )}

      {/* Primary Command Row */}
      <div className="relative flex items-center gap-2.5">
        <button
          type="button"
          data-testid="launch-primary-btn"
          onClick={handlePrimaryClick}
          disabled={isLaunching || isStopping}
          className="flex h-[54px] min-w-[214px] items-center justify-center gap-2.5 rounded-full px-8 text-[16px] font-bold shadow-[0_10px_28px_rgba(0,0,0,0.42)] transition hover:brightness-105 active:scale-[0.985] disabled:opacity-70"
          style={{
            backgroundColor: isRunning ? '#ef4444' : 'var(--accent)',
            color: isRunning ? '#ffffff' : 'var(--accent-fg)',
          }}
        >
          {isLaunching || isStopping ? (
            <>
              <Loader2 className="h-5 w-5 animate-spin" />
              <span>{isStopping ? '正在停止...' : '正在启动...'}</span>
            </>
          ) : isRunning ? (
            <>
              <Square className="h-4 w-4 fill-current" />
              <span>停止游戏</span>
            </>
          ) : !server.isInstalled ? (
            <>
              <FolderOpen className="h-5 w-5" />
              <span>绑定游戏目录</span>
            </>
          ) : (
            <>
              <Play className="h-5 w-5 fill-current" />
              <span>开始游戏</span>
            </>
          )}
        </button>

        <button
          type="button"
          data-testid="launch-menu-btn"
          onClick={() => {
            setAccountOpen(false);
            setMenuOpen((v) => !v);
          }}
          className="hg-glass-btn relative flex h-[54px] w-[54px] items-center justify-center rounded-full text-zinc-100 ring-1 ring-white/15"
          title="更多操作"
        >
          <FrostLayer />
          <Menu className="h-5 w-5" />
        </button>

        {menuOpen && (
          <div className="hg-popover absolute bottom-[62px] right-0 z-30 w-52 rounded-2xl p-1.5 text-xs text-zinc-200">
            <button
              type="button"
              onClick={() => { setMenuOpen(false); void openOfficialLauncher(server.serverId); }}
              className="flex w-full items-center gap-2 rounded-xl px-3 py-2.5 hover:bg-white/10"
            >
              <ExternalLink className="h-4 w-4 text-zinc-300" />
              <span>唤起官方启动器（更新）</span>
            </button>
            <button
              type="button"
              onClick={() => { setMenuOpen(false); openModal('accounts'); }}
              className="flex w-full items-center gap-2 rounded-xl px-3 py-2.5 hover:bg-white/10"
            >
              <Users className="h-4 w-4 text-zinc-300" />
              <span>多账号管理</span>
            </button>
            <button
              type="button"
              onClick={() => { setMenuOpen(false); openModal('playtime'); }}
              className="flex w-full items-center gap-2 rounded-xl px-3 py-2.5 hover:bg-white/10"
            >
              <BarChart3 className="h-4 w-4 text-zinc-300" />
              <span>游玩时长统计</span>
            </button>
            <button
              type="button"
              onClick={() => { setMenuOpen(false); openModal('serverSettings'); }}
              className="flex w-full items-center gap-2 rounded-xl px-3 py-2.5 hover:bg-white/10"
            >
              <Settings2 className="h-4 w-4 text-zinc-300" />
              <span>区服设置</span>
            </button>
            <div className="my-1 h-px bg-white/10" />
            <button
              type="button"
              onClick={() => { setMenuOpen(false); void rpc('servers.openFolder', { serverId: server.serverId, kind: 'game' }); }}
              className="flex w-full items-center gap-2 rounded-xl px-3 py-2.5 hover:bg-white/10"
            >
              <FolderOpen className="h-4 w-4 text-zinc-300" />
              <span>打开游戏目录</span>
            </button>
            <button
              type="button"
              onClick={() => { setMenuOpen(false); void refreshServers(true); }}
              className="flex w-full items-center gap-2 rounded-xl px-3 py-2.5 hover:bg-white/10"
            >
              <RefreshCw className="h-4 w-4 text-zinc-300" />
              <span>重新扫描本机客户端</span>
            </button>
          </div>
        )}
      </div>
    </div>
  );
}
