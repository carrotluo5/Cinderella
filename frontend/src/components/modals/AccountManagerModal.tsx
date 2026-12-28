import { useEffect, useState } from 'react';
import {
  AlertTriangle,
  Check,
  Edit3,
  Eraser,
  FolderOpen,
  Plus,
  RefreshCw,
  Save,
  ShieldCheck,
  Star,
  Trash2,
  Upload,
  UserCheck,
} from 'lucide-react';
import { rpc } from '../../bridge/client';
import type { AccountState } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { formatChannelName, formatShortHash, formatUnixMsDate, formatUnixSeconds } from '../../utils/format';
import { ModalShell } from './ModalShell';

export function AccountManagerModal() {
  const servers = useLauncherStore((s) => s.servers);
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const accountsMap = useLauncherStore((s) => s.accounts);
  const loadAccounts = useLauncherStore((s) => s.loadAccounts);
  const pushToast = useLauncherStore((s) => s.pushToast);
  const closeModal = useLauncherStore((s) => s.closeModal);

  const server = servers.find((s) => s.serverId === selectedServerId);
  const accState: AccountState | undefined = accountsMap[selectedServerId];

  const [newRemark, setNewRemark] = useState('');
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editingText, setEditingText] = useState('');
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);
  const [confirmClear, setConfirmClear] = useState(false);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    void loadAccounts(selectedServerId).catch(() => {});
  }, [selectedServerId, loadAccounts]);

  if (!server) return null;

  const showError = (err: unknown) =>
    pushToast('error', err instanceof Error ? err.message : String(err));

  const runAction = async (fn: () => Promise<unknown>, okMsg?: string) => {
    if (busy) return;
    setBusy(true);
    try {
      await fn();
      await loadAccounts(server.serverId);
      if (okMsg) pushToast('success', okMsg);
    } catch (err) {
      showError(err);
    } finally {
      setBusy(false);
    }
  };

  const handleAdd = () => {
    const trimmed = newRemark.trim();
    if (!trimmed) return;
    void runAction(async () => {
      await rpc('accounts.add', { serverId: server.serverId, remark: trimmed });
      setNewRemark('');
    }, `已创建账号槽位「${trimmed}」。`);
  };

  const handleImportActive = () => {
    void runAction(async () => {
      await rpc('accounts.importActive', {
        serverId: server.serverId,
        remark: newRemark.trim() || undefined,
      });
      setNewRemark('');
    }, '已将当前客户端活跃账号保存为完整快照。');
  };

  const handleRenameSubmit = (id: string) => {
    const trimmed = editingText.trim();
    if (!trimmed) return;
    void runAction(async () => {
      await rpc('accounts.rename', { serverId: server.serverId, accountId: id, remark: trimmed });
      setEditingId(null);
    });
  };

  const activeDet = accState?.activeDetected;
  const cachedList = accState?.cachedDetected ?? [];
  const isBili = server.serverId === 'bilibili';

  return (
    <ModalShell
      title={isBili ? `B服多账号快照管理 — ${server.displayName}` : `HeSDK 多账号快照管理 — ${server.displayName}`}
      subtitle={
        isBili
          ? '支持 Bilibili PC SDK（gamecache_17658）本地登录态切换与持久化防清理备份，不读取或保存明文令牌；请在关闭游戏后执行切换。'
          : '仅读写本地会话元数据与原子备份文件，不读取或保存明文令牌；请在关闭游戏后执行切换。'
      }
      widthClass="w-[820px]"
      onClose={closeModal}
      footer={
        <div className="flex w-full items-center justify-between">
          <div className="flex items-center gap-2">
            <button
              type="button"
              disabled={!isBili && !server.isInstalled}
              onClick={() => void rpc('servers.openFolder', { serverId: server.serverId, kind: 'hesdk' }).catch(showError)}
              className="flex items-center gap-1.5 rounded-lg border border-white/12 bg-white/[0.04] px-3 py-1.5 text-xs text-zinc-300 transition hover:bg-white/10 disabled:opacity-40"
            >
              <FolderOpen className="h-3.5 w-3.5" />
              <span>{isBili ? '打开账号缓存目录' : '打开 HeSDK 目录'}</span>
            </button>
            <button
              type="button"
              disabled={busy}
              onClick={() => void runAction(() => loadAccounts(server.serverId), '已重新检测本地登录态。')}
              className="flex items-center gap-1.5 rounded-lg border border-white/12 bg-white/[0.04] px-3 py-1.5 text-xs text-zinc-300 transition hover:bg-white/10 disabled:opacity-40"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              <span>刷新检测</span>
            </button>
          </div>
          <button
            type="button"
            onClick={closeModal}
            className="rounded-lg bg-white/10 px-4 py-1.5 text-xs font-medium text-white hover:bg-white/20"
          >
            完成
          </button>
        </div>
      }
    >
      <div className="flex flex-col gap-4">
        {accState?.isGameRunning && (
          <div className="flex items-center gap-2 rounded-xl border border-amber-400/30 bg-amber-500/10 px-3.5 py-2.5 text-xs text-amber-200">
            <AlertTriangle className="h-4 w-4 shrink-0" />
            <span>检测到{server.shortLabel}正在运行，账号切换与清缓存操作已锁定（退出游戏后恢复）。</span>
          </div>
        )}

        {/* Live SDK Detection Summary Card */}
        <section className="rounded-2xl border border-white/10 bg-black/25 p-4">
          <div className="mb-3 flex items-center justify-between">
            <div className="flex items-center gap-2 text-xs font-semibold text-white">
              <ShieldCheck className="h-4 w-4" style={{ color: 'var(--accent)' }} />
              <span>{isBili ? '本地 Bilibili SDK 登录态实时检测' : '本地 HeSDK 登录态实时检测'}</span>
            </div>
            {!confirmClear ? (
              <button
                type="button"
                disabled={busy || Boolean(accState?.isGameRunning) || !activeDet}
                onClick={() => setConfirmClear(true)}
                className="flex items-center gap-1.5 rounded-lg border border-white/12 bg-white/[0.04] px-2.5 py-1 text-[11px] text-zinc-300 transition hover:border-amber-400/40 hover:bg-amber-500/15 hover:text-amber-200 disabled:opacity-40"
                title="先自动备份当前快照，再安全移除本地登录文件以登录新账号（避免游戏内注销作废旧令牌）"
              >
                <Eraser className="h-3.5 w-3.5" />
                <span>安全清缓存以登录新号</span>
              </button>
            ) : (
              <div className="flex items-center gap-1.5 text-[11px]">
                <span className="text-amber-200">确认清空？（将自动备份到 _last_before_clear）</span>
                <button
                  type="button"
                  disabled={busy}
                  onClick={() => {
                    setConfirmClear(false);
                    void runAction(
                      () => rpc('accounts.prepareNewLogin', { serverId: server.serverId }),
                      '已备份并清空当前登录缓存，下次启动可登录新账号。',
                    );
                  }}
                  className="rounded bg-amber-500/25 px-2 py-0.5 font-semibold text-amber-200 hover:bg-amber-500/35"
                >
                  确认
                </button>
                <button
                  type="button"
                  onClick={() => setConfirmClear(false)}
                  className="rounded bg-white/10 px-2 py-0.5 text-zinc-300 hover:bg-white/20"
                >
                  取消
                </button>
              </div>
            )}
          </div>

          {accState?.inspectionError ? (
            <div className="text-xs text-red-300">{accState.inspectionError}</div>
          ) : !accState?.sdkDirExists ? (
            <div className="text-xs text-zinc-400">
              {isBili
                ? '未检测到 Bilibili 账号缓存目录（%TEMP%\\gamecache_17658），请先启动并登录一次 B 服客户端。'
                : `未检测到 HeSDK 数据目录，请先启动一次${server.shortLabel}客户端。`}
            </div>
          ) : !activeDet && cachedList.length === 0 ? (
            <div className="text-xs text-zinc-400">当前客户端尚未登录账号。启动游戏并完成登录后，点击「刷新检测」即可一键保存。</div>
          ) : (
            <div className="flex flex-col gap-2.5">
              {activeDet && (
                <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-emerald-400/20 bg-emerald-500/[0.06] px-3.5 py-2.5">
                  <div className="min-w-0">
                    <div className="flex items-center gap-2 text-xs">
                      <UserCheck className="h-3.5 w-3.5 text-emerald-300" />
                      <span className="font-semibold text-white">{activeDet.nickname || '未读取昵称'}</span>
                      <span className="rounded bg-emerald-500/20 px-1.5 py-0.5 text-[10px] text-emerald-200">
                        {isBili ? '当前活跃 (B站SDK)' : '当前活跃 (onekey)'}
                      </span>
                      <span className="rounded bg-white/10 px-1.5 py-0.5 text-[10px] text-zinc-200">
                        {formatChannelName(activeDet.channelName)}
                      </span>
                      {activeDet.isExpired && (
                        <span className="rounded bg-red-500/20 px-1.5 py-0.5 text-[10px] text-red-200">已过期</span>
                      )}
                    </div>
                    <div className="font-mono-tech mt-1 flex flex-wrap gap-3 text-[11px] text-zinc-400">
                      <span>区服: {activeDet.gameServerId || '-'}</span>
                      <span>UID哈希: {formatShortHash(activeDet.sdkUidHash)}</span>
                      <span>登录: {formatUnixSeconds(activeDet.userLoginTime)}</span>
                      <span>到期: {formatUnixMsDate(activeDet.expireTime)}</span>
                    </div>
                  </div>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={handleImportActive}
                    className="flex shrink-0 items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-semibold transition hover:brightness-105 disabled:opacity-50"
                    style={{ backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }}
                  >
                    <Save className="h-3.5 w-3.5" />
                    <span>{activeDet.matchedSlotId ? '更新已绑定槽位' : '一键保存当前账号'}</span>
                  </button>
                </div>
              )}

              {cachedList.map((cached) => (
                <div
                  key={cached.sdkUidHash}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-amber-400/20 bg-amber-500/[0.05] px-3.5 py-2.5 text-xs"
                >
                  <div className="min-w-0">
                    <div className="flex items-center gap-2">
                      <span className="font-semibold text-amber-100">{cached.nickname || '历史缓存账号'}</span>
                      <span className="rounded bg-amber-500/20 px-1.5 py-0.5 text-[10px] text-amber-200">
                        UserData 缓存
                      </span>
                      <span className="rounded bg-white/10 px-1.5 py-0.5 text-[10px] text-zinc-200">
                        {formatChannelName(cached.channelName)}
                      </span>
                      {cached.matchedSlotId && (
                        <span className="rounded bg-emerald-500/20 px-1.5 py-0.5 text-[10px] text-emerald-200">
                          已在槽位中
                        </span>
                      )}
                    </div>
                    <div className="font-mono-tech mt-1 text-[11px] text-zinc-400">
                      区服: {cached.gameServerId || '-'} · UID哈希: {formatShortHash(cached.sdkUidHash)} · 登录: {formatUnixSeconds(cached.userLoginTime)}
                    </div>
                  </div>
                  <span className="max-w-[240px] text-[10px] leading-relaxed text-amber-200/80">
                    {cached.matchedSlotId
                      ? '已关联本地槽位。'
                      : '提示：请先保存上方当前账号，再点击「安全清缓存」或切入该号登录一次，即可录入为独立完整快照。'}
                  </span>
                </div>
              ))}
            </div>
          )}
        </section>

        {/* Add Account Slot Bar */}
        <div className="flex items-center gap-2.5">
          <input
            type="text"
            value={newRemark}
            onChange={(e) => setNewRemark(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') handleAdd();
            }}
            placeholder="输入新槽位备注（如：官服主号 / B站小号）..."
            className="flex-1 rounded-xl border border-white/15 bg-black/40 px-3.5 py-2.5 text-sm text-white placeholder-zinc-500 outline-none transition focus:border-white/40"
          />
          <button
            type="button"
            disabled={busy || !newRemark.trim()}
            onClick={handleAdd}
            className="flex items-center gap-1.5 rounded-xl border border-white/15 bg-white/8 px-4 py-2.5 text-xs font-semibold text-white transition hover:bg-white/15 disabled:opacity-40"
          >
            <Plus className="h-4 w-4" />
            <span>添加空槽位</span>
          </button>
        </div>

        {/* Account Slots List */}
        <div className="flex flex-col gap-2">
          {!accState || accState.accounts.length === 0 ? (
            <div className="rounded-xl border border-dashed border-white/12 py-8 text-center text-xs text-zinc-400">
              尚未添加账号槽位。推荐直接点击上方「一键保存当前账号」。
            </div>
          ) : (
            accState.accounts.map((acc) => {
              const isEditing = editingId === acc.id;
              const isConfirmDel = confirmDeleteId === acc.id;
              return (
                <div
                  key={acc.id}
                  className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/10 bg-white/[0.03] px-4 py-3"
                >
                  <div className="flex min-w-0 flex-1 items-center gap-3">
                    <input
                      type="checkbox"
                      checked={acc.enabled}
                      onChange={(e) =>
                        void runAction(() =>
                          rpc('accounts.setEnabled', {
                            serverId: server.serverId,
                            accountId: acc.id,
                            enabled: e.target.checked,
                          }),
                        )
                      }
                      title="启用后可在启动栏下拉框中选择"
                      className="h-4 w-4 accent-[var(--accent)]"
                    />

                    {isEditing ? (
                      <div className="flex items-center gap-1.5">
                        <input
                          type="text"
                          value={editingText}
                          onChange={(e) => setEditingText(e.target.value)}
                          onKeyDown={(e) => {
                            if (e.key === 'Enter') handleRenameSubmit(acc.id);
                            else if (e.key === 'Escape') {
                              e.preventDefault();
                              e.stopPropagation();
                              setEditingId(null);
                            }
                          }}
                          autoFocus
                          className="rounded border border-white/25 bg-black/50 px-2.5 py-1 text-sm text-white outline-none"
                        />
                        <button
                          type="button"
                          onClick={() => handleRenameSubmit(acc.id)}
                          className="rounded bg-emerald-500/20 p-1.5 text-emerald-300 hover:bg-emerald-500/30"
                        >
                          <Check className="h-3.5 w-3.5" />
                        </button>
                      </div>
                    ) : (
                      <div className="min-w-0">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="truncate text-sm font-medium text-white">{acc.remark}</span>
                          {acc.isDefault && (
                            <span
                              className="rounded px-1.5 py-0.5 text-[10px] font-semibold"
                              style={{ backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }}
                            >
                              默认
                            </span>
                          )}
                          {acc.isActiveNow && (
                            <span className="rounded bg-emerald-500/20 px-1.5 py-0.5 text-[10px] text-emerald-300">
                              当前客户端
                            </span>
                          )}
                          <span
                            className={`rounded px-1.5 py-0.5 text-[10px] ${
                              acc.hasSnapshot ? 'bg-sky-500/15 text-sky-200' : 'bg-zinc-700/50 text-zinc-400'
                            }`}
                          >
                            {acc.hasSnapshot ? '已存快照' : '空槽位'}
                          </span>
                        </div>
                        <div className="font-mono-tech mt-0.5 text-[11px] text-zinc-400">
                          {acc.nickname || '未记录昵称'}
                          {acc.channelName ? ` · ${formatChannelName(acc.channelName)}` : ''}
                          {acc.gameServerId ? ` · 服${acc.gameServerId}` : ''}
                          {acc.sdkUidHash ? ` · ${formatShortHash(acc.sdkUidHash)}` : ''}
                          {acc.lastCapturedAt ? ` · 备份于 ${acc.lastCapturedAt}` : ''}
                        </div>
                      </div>
                    )}
                  </div>

                  <div className="flex shrink-0 items-center gap-1.5">
                    <button
                      type="button"
                      disabled={busy || !activeDet}
                      onClick={() =>
                        void runAction(
                          () => rpc('accounts.backup', { serverId: server.serverId, accountId: acc.id }),
                          `已将当前登录态保存至「${acc.remark}」。`,
                        )
                      }
                      className="flex items-center gap-1 rounded-lg border border-white/12 bg-white/[0.05] px-2.5 py-1.5 text-xs text-zinc-200 transition hover:bg-white/12 disabled:opacity-40"
                    >
                      <Save className="h-3.5 w-3.5" />
                      <span>覆盖保存</span>
                    </button>

                    {acc.hasSnapshot && (
                      <button
                        type="button"
                        disabled={busy || Boolean(accState.isGameRunning)}
                        onClick={() =>
                          void runAction(
                            () => rpc('accounts.apply', { serverId: server.serverId, accountId: acc.id, setAsDefault: true }),
                            `已切换至「${acc.remark}」并设为默认账号。`,
                          )
                        }
                        className="flex items-center gap-1 rounded-lg border border-white/12 bg-white/[0.05] px-2.5 py-1.5 text-xs text-zinc-200 transition hover:bg-white/12 disabled:opacity-40"
                      >
                        <Upload className="h-3.5 w-3.5" />
                        <span>立即应用</span>
                      </button>
                    )}

                    <button
                      type="button"
                      disabled={busy}
                      onClick={() =>
                        void runAction(() =>
                          rpc('accounts.setDefault', { serverId: server.serverId, accountId: acc.id }),
                        )
                      }
                      title="设为默认启动账号"
                      className="rounded-lg border border-white/12 bg-white/[0.05] p-1.5 text-zinc-300 hover:bg-white/12"
                    >
                      <Star className={`h-3.5 w-3.5 ${acc.isDefault ? 'fill-current text-amber-300' : ''}`} />
                    </button>

                    <button
                      type="button"
                      onClick={() => {
                        setEditingId(acc.id);
                        setEditingText(acc.remark);
                      }}
                      title="重命名"
                      className="rounded-lg border border-white/12 bg-white/[0.05] p-1.5 text-zinc-300 hover:bg-white/12"
                    >
                      <Edit3 className="h-3.5 w-3.5" />
                    </button>

                    {isConfirmDel ? (
                      <div className="flex items-center gap-1">
                        <button
                          type="button"
                          onClick={() => {
                            setConfirmDeleteId(null);
                            void runAction(
                              () => rpc('accounts.delete', { serverId: server.serverId, accountId: acc.id }),
                              `已删除槽位「${acc.remark}」。`,
                            );
                          }}
                          className="rounded bg-red-500/30 px-2 py-1 text-[11px] text-red-200 hover:bg-red-500/45"
                        >
                          确定
                        </button>
                        <button
                          type="button"
                          onClick={() => setConfirmDeleteId(null)}
                          className="rounded bg-white/10 px-2 py-1 text-[11px] text-zinc-300"
                        >
                          取消
                        </button>
                      </div>
                    ) : (
                      <button
                        type="button"
                        onClick={() => setConfirmDeleteId(acc.id)}
                        title="删除槽位"
                        className="rounded-lg border border-white/12 bg-white/[0.05] p-1.5 text-zinc-400 hover:bg-red-500/20 hover:text-red-300"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    )}
                  </div>
                </div>
              );
            })
          )}
        </div>

        <p className="text-[11px] leading-relaxed text-zinc-500">
          {isBili
            ? '提示：B 服登录态保存在 %TEMP%\\gamecache_17658 中，系统清理临时文件可能导致掉线；保存快照后启动 B 服时若缓存缺失会自动从默认快照恢复。切换新号前请先保存当前账号 → 点上方「安全清缓存以登录新号」→ 启动登录新号 → 退出后再保存。'
            : '提示：请勿在游戏内点击「退出登录」来切换账号，否则服务端可能会注销旧令牌。正确方式为：保存当前账号 → 点上方「安全清缓存以登录新号」→ 启动并登录新号 → 退出游戏后再点「一键保存当前账号」。快照受 Windows DPAPI 保护，仅限本机当前用户使用。'}
        </p>
      </div>
    </ModalShell>
  );
}
