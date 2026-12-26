import { useEffect, useState } from 'react';
import { ArrowDownToLine, ExternalLink, RefreshCw } from 'lucide-react';
import { isWebView2, rpc } from '../bridge/client';
import type { AppUpdateInfo, UpdateMirrorInfo } from '../bridge/types';
import { useLauncherStore } from '../store/useLauncherStore';
import { formatBytes } from '../utils/format';

export function AppUpdatePanel() {
  const settings = useLauncherStore((s) => s.settings);
  const updateSettings = useLauncherStore((s) => s.updateSettings);
  const [mirrors, setMirrors] = useState<UpdateMirrorInfo[]>([]);
  const [update, setUpdate] = useState<AppUpdateInfo | null>(null);
  const [phase, setPhase] = useState<'idle' | 'checking' | 'downloading' | 'installing'>('idle');
  const [error, setError] = useState('');

  const busy = phase !== 'idle';
  const native = isWebView2();
  const useMirror = settings?.useUpdateMirror ?? true;
  const actionClass =
    'inline-flex items-center gap-2 rounded-lg border border-white/12 bg-white/[0.04] px-3 py-2 text-xs font-medium text-white transition hover:bg-white/12 disabled:opacity-45';

  useEffect(() => {
    void rpc<UpdateMirrorInfo[]>('app.getUpdateMirrors')
      .then((list) => {
        if (Array.isArray(list)) setMirrors(list);
      })
      .catch(() => {});
  }, []);

  const mirrorHost = (prefix: string) => {
    try {
      return new URL(prefix).hostname;
    } catch {
      return prefix;
    }
  };

  async function checkUpdate() {
    setPhase('checking');
    setError('');
    setUpdate(null);
    try {
      setUpdate(await rpc<AppUpdateInfo>('app.checkUpdate', { useMirror }));
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
    } finally {
      setPhase('idle');
    }
  }

  async function installUpdate() {
    setPhase('downloading');
    setError('');
    try {
      const prepared = await rpc<AppUpdateInfo>('app.prepareUpdate', { useMirror });
      setUpdate(prepared);
      if (!prepared.available) {
        setPhase('idle');
        return;
      }
      setPhase('installing');
      await rpc('app.installUpdate');
    } catch (err) {
      setError(err instanceof Error ? err.message : String(err));
      setPhase('idle');
    }
  }

  const routeChain = mirrors.length > 0
    ? useMirror
      ? `${mirrors.map((m) => mirrorHost(m.prefix)).join(' → ')} → GitHub 直连`
      : `GitHub 直连 → ${mirrors.map((m) => mirrorHost(m.prefix)).join(' → ')}`
    : useMirror
      ? '内置加速镜像 → GitHub 直连'
      : 'GitHub 直连优先';

  const status = phase === 'checking'
    ? useMirror
      ? '正在通过加速镜像检查最新版本（失败自动回退 GitHub）…'
      : '正在直连 GitHub 检查最新版本…'
    : phase === 'downloading'
      ? '正在下载并校验更新包（SHA-256 与文件清单）…'
      : phase === 'installing'
        ? '正在关闭启动器并安装更新…'
        : update?.available
          ? `可更新到 v${update.latestVersion}${update.downloadBytes > 0 ? `（${formatBytes(update.downloadBytes)}）` : ''}${update.sourceName ? ` · via ${update.sourceName}` : ''}`
          : update
            ? `当前版本已是最新版本${update.sourceName ? `（via ${update.sourceName}）` : ''}。`
            : native
              ? ''
              : '请在桌面启动器内执行更新检查与安装。';

  return (
    <section className="w-full rounded-xl border border-white/10 bg-white/[0.03] p-4 text-left">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-sm font-semibold text-white">启动器更新</h3>
        <span className="rounded-full bg-white/[0.08] px-2.5 py-0.5 text-[10px] font-medium text-zinc-200">
          {useMirror ? '镜像加速优先 · GitHub 兜底' : 'GitHub 直连优先'}
        </span>
      </div>

      <label className="mt-3 flex cursor-pointer items-center gap-2.5 text-xs text-zinc-200">
        <input
          type="checkbox"
          checked={useMirror}
          disabled={busy}
          onChange={(e) => void updateSettings({ useUpdateMirror: e.target.checked })}
          className="h-3.5 w-3.5 accent-[var(--accent)]"
        />
        <span>优先使用内置国内加速镜像（失败自动回退 GitHub 直连）</span>
      </label>

      <div className="font-mono-tech mt-2 break-words text-[10px] leading-relaxed text-zinc-400">
        线路顺序：{routeChain}
      </div>

      {(status || error) && (
        <p
          role={error ? 'alert' : 'status'}
          className={`mt-2.5 break-words text-xs ${error ? 'text-red-300' : 'text-zinc-300'}`}
        >
          {error || status}
        </p>
      )}

      <div className="mt-3 flex flex-wrap gap-2">
        <button
          type="button"
          className={actionClass}
          disabled={!native || busy}
          onClick={() => void checkUpdate()}
        >
          <RefreshCw className={`h-3.5 w-3.5 ${phase === 'checking' ? 'animate-spin' : ''}`} />
          <span>检查更新</span>
        </button>

        {update?.available && (
          <button
            type="button"
            className="inline-flex items-center gap-2 rounded-lg px-3 py-2 text-xs font-semibold transition hover:brightness-105 disabled:opacity-45"
            style={{ backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }}
            disabled={busy}
            onClick={() => void installUpdate()}
          >
            <ArrowDownToLine className="h-3.5 w-3.5" />
            <span>下载、安装并重启</span>
          </button>
        )}

        {update?.releaseUrl && (
          <button
            type="button"
            className={actionClass}
            onClick={() =>
              void rpc('app.openExternal', { url: update.releaseUrl }).catch((err: unknown) => {
                setError(err instanceof Error ? err.message : String(err));
              })
            }
          >
            <ExternalLink className="h-3.5 w-3.5" />
            <span>GitHub 发布说明</span>
          </button>
        )}
      </div>
    </section>
  );
}
