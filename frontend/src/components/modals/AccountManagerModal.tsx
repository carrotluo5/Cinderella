import { useEffect, useState } from 'react';
import { AccountAddBar, AccountSlotRow, type AccountSlotBadge } from '@launcher-kit/ui';
import {
  AlertTriangle,
  Eraser,
  FolderOpen,
  RefreshCw,
  Save,
} from 'lucide-react';
import { rpc } from '../../bridge/client';
import type { AccountState } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { formatChannelName, formatShortHash, formatUnixSeconds } from '../../utils/format';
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
    }, '已保存当前账号。');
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
  const unmatchedCached = cachedList.filter((c) => !c.matchedSlotId);
  const isBili = server.serverId === 'bilibili';

  const cachedTooltip = cachedList
    .map((c) =>
      [
        c.nickname || '历史缓存',
        formatChannelName(c.channelName),
        c.gameServerId ? `服${c.gameServerId}` : '',
        c.userLoginTime ? formatUnixSeconds(c.userLoginTime) : '',
      ]
        .filter(Boolean)
        .join(' · '),
    )
    .join('\n');

  const activeTooltip = activeDet
    ? [
        activeDet.nickname || '未读取昵称',
        formatChannelName(activeDet.channelName),
        activeDet.gameServerId ? `服${activeDet.gameServerId}` : '',
        activeDet.sdkUidHash ? `UID ${formatShortHash(activeDet.sdkUidHash)}` : '',
        activeDet.userLoginTime ? `登录 ${formatUnixSeconds(activeDet.userLoginTime)}` : '',
      ]
        .filter(Boolean)
        .join(' · ')
    : undefined;

  return (
    <ModalShell
      title={`多账号切换 — ${server.displayName}`}
      subtitle={
        accState?.inspectionError
          ? '读取本地登录缓存失败'
          : accState?.sdkDirExists
            ? '已识别本地登录缓存，可直接记录或切换账号'
            : '请先启动并登录一次游戏以识别本地缓存'
      }
      widthClass="w-[820px]"
      onClose={closeModal}
    >
      <div className="flex flex-col gap-3.5">
        {accState?.isGameRunning && (
          <div className="flex items-center gap-2 rounded-xl border border-amber-400/30 bg-amber-500/10 px-3 py-2 text-xs text-amber-200">
            <AlertTriangle className="h-4 w-4 shrink-0" />
            <span>游戏运行中，退出游戏后可切换账号。</span>
          </div>
        )}

        <AccountAddBar
          value={newRemark}
          onChange={setNewRemark}
          onSubmit={handleAdd}
          disabled={busy}
          placeholder="输入新账号备注（如：大号 / 小号）..."
          buttonLabel="添加账号槽位"
        />

        {/* Single-line live status & utility bar */}
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-white/10 bg-white/[0.025] px-3 py-2 text-xs">
          <div className="flex min-w-0 flex-1 items-center gap-2" title={activeTooltip}>
            {accState?.inspectionError ? (
              <span className="truncate text-red-300">{accState.inspectionError}</span>
            ) : activeDet ? (
              <>
                <span className="h-2 w-2 shrink-0 rounded-full bg-emerald-400" />
                <span className="shrink-0 text-zinc-400">当前登录：</span>
                <span className="truncate font-medium text-white">
                  {activeDet.nickname || '未读取昵称'}
                </span>
                {activeDet.isExpired && (
                  <span className="shrink-0 rounded bg-red-500/20 px-1.5 py-0.5 text-[10px] leading-none text-red-200">
                    已过期
                  </span>
                )}
                {unmatchedCached.length > 0 && (
                  <span
                    className="shrink-0 rounded bg-amber-500/15 px-1.5 py-0.5 text-[10px] leading-none text-amber-200"
                    title={cachedTooltip}
                  >
                    +{unmatchedCached.length} 历史缓存
                  </span>
                )}
              </>
            ) : cachedList.length > 0 ? (
              <>
                <span className="h-2 w-2 shrink-0 rounded-full bg-zinc-500" />
                <span className="shrink-0 text-zinc-400">未登录</span>
                <span
                  className="shrink-0 rounded bg-amber-500/15 px-1.5 py-0.5 text-[10px] leading-none text-amber-200"
                  title={cachedTooltip}
                >
                  {cachedList.length} 条历史缓存
                </span>
              </>
            ) : (
              <>
                <span className="h-2 w-2 shrink-0 rounded-full bg-zinc-500" />
                <span className="truncate text-zinc-400">当前未登录</span>
              </>
            )}
          </div>

          <div className="flex shrink-0 items-center gap-1.5">
            {activeDet && !activeDet.matchedSlotId && (
              <button
                type="button"
                disabled={busy}
                onClick={handleImportActive}
                className="flex items-center gap-1 whitespace-nowrap rounded-lg px-2.5 py-1 text-[11px] font-semibold transition hover:brightness-105 disabled:opacity-45"
                style={{ backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }}
              >
                <Save className="h-3 w-3" />
                <span>一键保存</span>
              </button>
            )}

            {!confirmClear ? (
              <button
                type="button"
                disabled={busy || Boolean(accState?.isGameRunning) || !activeDet}
                onClick={() => setConfirmClear(true)}
                className="flex items-center gap-1 whitespace-nowrap rounded-lg border border-white/12 bg-white/[0.04] px-2.5 py-1 text-[11px] text-zinc-300 transition hover:border-amber-400/40 hover:bg-amber-500/15 hover:text-amber-200 disabled:opacity-40"
                title="先自动备份再清空缓存，避免游戏内退出注销旧令牌"
              >
                <Eraser className="h-3 w-3" />
                <span>清缓存登录新号</span>
              </button>
            ) : (
              <div className="flex items-center gap-1 text-[11px]">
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
                  className="rounded bg-amber-500/25 px-2 py-1 font-semibold text-amber-200 hover:bg-amber-500/35"
                >
                  确认
                </button>
                <button
                  type="button"
                  onClick={() => setConfirmClear(false)}
                  className="rounded bg-white/10 px-2 py-1 text-zinc-300 hover:bg-white/20"
                >
                  取消
                </button>
              </div>
            )}

            <button
              type="button"
              disabled={busy}
              onClick={() => void runAction(() => loadAccounts(server.serverId), '已刷新检测。')}
              className="flex h-7 w-7 items-center justify-center rounded-lg border border-white/12 bg-white/[0.04] text-zinc-300 transition hover:bg-white/10 hover:text-white disabled:opacity-40"
              title="刷新检测"
            >
              <RefreshCw className="h-3.5 w-3.5" />
            </button>

            <button
              type="button"
              disabled={!isBili && !server.isInstalled}
              onClick={() =>
                void rpc('servers.openFolder', { serverId: server.serverId, kind: 'hesdk' }).catch(showError)
              }
              className="flex h-7 w-7 items-center justify-center rounded-lg border border-white/12 bg-white/[0.04] text-zinc-300 transition hover:bg-white/10 hover:text-white disabled:opacity-40"
              title={isBili ? '打开账号缓存目录' : '打开账号目录'}
            >
              <FolderOpen className="h-3.5 w-3.5" />
            </button>
          </div>
        </div>

        {/* Account Slots List */}
        <div className="flex flex-col gap-2">
          {!accState || accState.accounts.length === 0 ? (
            <div className="rounded-xl border border-dashed border-white/12 py-10 text-center text-xs text-zinc-400">
              暂无账号，在上方添加槽位后点击「记录当前登录」，或直接点「一键保存」。
            </div>
          ) : (
            accState.accounts.map((acc) => {
              const badges: AccountSlotBadge[] = [];
              if (acc.isDefault) badges.push({ label: '默认', tone: 'accent' });
              if (acc.isActiveNow) badges.push({ label: '当前', tone: 'info' });
              badges.push({
                label: acc.hasSnapshot ? '已备份' : '未备份',
                tone: acc.hasSnapshot ? 'success' : 'neutral',
              });

              const subtitle =
                [acc.nickname, acc.channelName ? formatChannelName(acc.channelName) : '']
                  .filter(Boolean)
                  .join(' · ') || undefined;

              const subtitleTitle = [
                acc.nickname || '',
                acc.channelName ? formatChannelName(acc.channelName) : '',
                acc.gameServerId ? `服${acc.gameServerId}` : '',
                acc.sdkUidHash ? `UID ${formatShortHash(acc.sdkUidHash)}` : '',
                acc.lastCapturedAt ? `备份于 ${acc.lastCapturedAt}` : '',
              ]
                .filter(Boolean)
                .join(' · ') || undefined;

              return (
                <AccountSlotRow
                  key={acc.id}
                  remark={acc.remark}
                  subtitle={subtitle}
                  subtitleTitle={subtitleTitle}
                  enabled={acc.enabled}
                  onToggleEnabled={(checked) =>
                    void runAction(() =>
                      rpc('accounts.setEnabled', {
                        serverId: server.serverId,
                        accountId: acc.id,
                        enabled: checked,
                      }),
                    )
                  }
                  badges={badges}
                  isDefault={acc.isDefault}
                  isEditing={editingId === acc.id}
                  editingText={editingText}
                  onEditingTextChange={setEditingText}
                  onStartEdit={() => {
                    setEditingId(acc.id);
                    setEditingText(acc.remark);
                  }}
                  onSubmitEdit={() => handleRenameSubmit(acc.id)}
                  onCancelEdit={() => setEditingId(null)}
                  backupLabel="记录当前登录"
                  backupDisabled={busy || !activeDet}
                  onBackup={() =>
                    void runAction(
                      () => rpc('accounts.backup', { serverId: server.serverId, accountId: acc.id }),
                      `已保存当前登录态到账号「${acc.remark}」。`,
                    )
                  }
                  hasSnapshot={acc.hasSnapshot}
                  applyLabel="应用"
                  applyDisabled={busy || Boolean(accState.isGameRunning)}
                  onApply={() =>
                    void runAction(
                      () =>
                        rpc('accounts.apply', {
                          serverId: server.serverId,
                          accountId: acc.id,
                          setAsDefault: true,
                        }),
                      `已切换为「${acc.remark}」并设为默认账号。`,
                    )
                  }
                  defaultDisabled={busy}
                  onSetDefault={() =>
                    void runAction(() =>
                      rpc('accounts.setDefault', { serverId: server.serverId, accountId: acc.id }),
                    )
                  }
                  isConfirmDelete={confirmDeleteId === acc.id}
                  onRequestDelete={() => setConfirmDeleteId(acc.id)}
                  onCancelDelete={() => setConfirmDeleteId(null)}
                  onConfirmDelete={() => {
                    setConfirmDeleteId(null);
                    void runAction(
                      () => rpc('accounts.delete', { serverId: server.serverId, accountId: acc.id }),
                      `已删除槽位「${acc.remark}」。`,
                    );
                  }}
                />
              );
            })
          )}
        </div>

        <p className="text-[11px] text-zinc-500">
          切号请勿在游戏内点退出登录，先保存再用「清缓存」登录新号。
        </p>
      </div>
    </ModalShell>
  );
}
