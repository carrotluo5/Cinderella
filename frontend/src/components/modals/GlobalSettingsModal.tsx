import { useEffect, useState } from 'react';
import { FolderOpen, RefreshCw, Trash2 } from 'lucide-react';
import { rpc } from '../../bridge/client';
import { useLauncherStore, type GlobalSettingsTab } from '../../store/useLauncherStore';
import { AppUpdatePanel } from '../AppUpdatePanel';
import { CinderellaAvatar } from '../CinderellaAvatar';
import { ModalShell } from './ModalShell';

const TABS: { id: GlobalSettingsTab; label: string }[] = [
  { id: 'general', label: '常规设置' },
  { id: 'appearance', label: '外观主题' },
  { id: 'logs', label: '运行日志' },
  { id: 'about', label: '关于项目' },
];

export function GlobalSettingsModal() {
  const settings = useLauncherStore((s) => s.settings);
  const appInfo = useLauncherStore((s) => s.appInfo);
  const tab = useLauncherStore((s) => s.globalSettingsTab);
  const openModal = useLauncherStore((s) => s.openModal);
  const updateSettings = useLauncherStore((s) => s.updateSettings);
  const closeModal = useLauncherStore((s) => s.closeModal);
  const pushToast = useLauncherStore((s) => s.pushToast);

  const [logsText, setLogsText] = useState('');

  useEffect(() => {
    if (tab !== 'logs') return;
    void rpc<{ text: string }>('logs.get', { maxLines: 300 })
      .then((res) => setLogsText(res.text || '（暂无日志）'))
      .catch(() => {});
  }, [tab]);

  if (!settings) return null;

  const toggle = (key: keyof typeof settings, title: string, desc: string) => (
    <label className="flex cursor-pointer items-center justify-between gap-4 rounded-xl border border-white/10 bg-white/[0.03] px-4 py-3">
      <div>
        <div className="text-xs font-semibold text-white">{title}</div>
        <div className="mt-0.5 text-[11px] text-zinc-400">{desc}</div>
      </div>
      <input
        type="checkbox"
        checked={Boolean(settings[key])}
        onChange={(e) => void updateSettings({ [key]: e.target.checked })}
        className="h-4 w-4 accent-[var(--accent)]"
      />
    </label>
  );

  return (
    <ModalShell
      title="全局设置"
      subtitle="Cinderella · 白银之城启动器"
      widthClass="w-[700px]"
      onClose={closeModal}
    >
      <div className="flex flex-col gap-4">
        <div className="flex gap-1.5 border-b border-white/10 pb-2">
          {TABS.map((t) => (
            <button
              key={t.id}
              type="button"
              onClick={() => openModal('globalSettings', t.id)}
              className={`rounded-lg px-3.5 py-1.5 text-xs font-medium transition ${
                tab === t.id ? 'font-bold' : 'text-zinc-400 hover:bg-white/6 hover:text-white'
              }`}
              style={tab === t.id ? { backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' } : undefined}
            >
              {t.label}
            </button>
          ))}
        </div>

        {tab === 'general' && (
          <div className="flex flex-col gap-2.5">
            {toggle('autoRefreshAccountOnExit', '游戏退出后自动刷新账号快照', '若当前客户端活跃账号已绑定到槽位，退出游戏时自动同步最新登录态')}
            {toggle('lowResourceMode', '游戏运行时低资源模式', '最小化且游戏运行中挂起 WebView2 渲染并暂停背景视频与轮播')}
            {toggle('showTrayIcon', '显示系统托盘图标', '支持从托盘快捷唤起主窗口或打开设置')}
            {toggle('closeToTray', '点击关闭按钮时最小化到托盘', '仅在托盘图标可见时生效')}
            {toggle('requireAdminOnStartup', '启动时自动请求管理员权限', '如遇游戏进程提权导致无法读取或结束进程可开启')}
          </div>
        )}

        {tab === 'appearance' && (
          <div className="grid grid-cols-3 gap-3 text-xs">
            {([
              ['server', '跟随当前区服', '官服苍蓝 / B服粉樱 / 国际服香槟金'],
              ['azure', '固定厄什栗苍蓝', '#84BDF7 蓝色助手形态色调'],
              ['champagne', '固定白银香槟金', '#E8D5A3 维多利亚怀表色调'],
            ] as const).map(([mode, title, desc]) => {
              const active = settings.accentMode === mode;
              return (
                <button
                  key={mode}
                  type="button"
                  onClick={() => void updateSettings({ accentMode: mode })}
                  className={`rounded-xl border p-3.5 text-left transition ${
                    active ? 'border-[var(--accent)] bg-white/10' : 'border-white/10 bg-black/25 hover:bg-white/6'
                  }`}
                >
                  <div className="font-semibold text-white">{title}</div>
                  <div className="mt-1 text-[11px] text-zinc-400">{desc}</div>
                </button>
              );
            })}
          </div>
        )}

        {tab === 'logs' && (
          <div className="flex flex-col gap-2.5">
            <div className="flex items-center justify-end gap-2 text-xs">
              <button
                type="button"
                onClick={() => void rpc<{ text: string }>('logs.get', { maxLines: 300 }).then((r) => setLogsText(r.text || '（暂无日志）'))}
                className="flex items-center gap-1 rounded-lg border border-white/12 px-2.5 py-1.5 text-zinc-300 hover:bg-white/10"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                <span>刷新</span>
              </button>
              <button
                type="button"
                onClick={() => void rpc('logs.clear').then(() => setLogsText('（暂无日志）')).then(() => pushToast('info', '已清空运行日志。'))}
                className="flex items-center gap-1 rounded-lg border border-white/12 px-2.5 py-1.5 text-zinc-300 hover:bg-white/10"
              >
                <Trash2 className="h-3.5 w-3.5" />
                <span>清空</span>
              </button>
              <button
                type="button"
                onClick={() => void rpc('logs.openFolder')}
                className="flex items-center gap-1 rounded-lg border border-white/12 px-2.5 py-1.5 text-zinc-300 hover:bg-white/10"
              >
                <FolderOpen className="h-3.5 w-3.5" />
                <span>打开日志目录</span>
              </button>
            </div>
            <pre className="font-mono-tech max-h-[300px] overflow-auto rounded-xl border border-white/10 bg-black/50 p-3 text-[11px] leading-relaxed text-zinc-300">
              {logsText}
            </pre>
          </div>
        )}

        {tab === 'about' && (
          <div className="flex flex-col items-center gap-3 py-3 text-center">
            <CinderellaAvatar className="h-[76px] w-[76px]" />
            <div className="text-lg font-bold text-white">Cinderella · 白银之城启动器</div>
            <div className="font-mono-tech text-xs text-zinc-400">
              版本 v{appInfo?.version ?? __CINDERELLA_VERSION__}
            </div>
            <p className="max-w-lg text-xs leading-relaxed text-zinc-400">
              面向《白银之城》（Silver Palace）PC 端的三服统一管理（国服官服 / B服 / 国际服）与多账号快照切换工具。本项目基于开源项目{' '}
              <button
                type="button"
                className="underline decoration-white/30 underline-offset-2 transition hover:text-white"
                onClick={() => void rpc('app.openExternal', { url: 'https://github.com/carrotluo5/TalosLauncher' })}
              >
                TalosLauncher
              </button>{' '}
              改造开发，保留 Apache-2.0 协议与完整致谢；所有账号快照受本机 Windows DPAPI 保护。
            </p>
            <div className="mt-1 flex items-center gap-2.5">
              <button
                type="button"
                onClick={() => void rpc('app.openExternal', { url: 'https://github.com/carrotluo5/Cinderella' })}
                className="rounded-xl px-4 py-2 text-xs font-semibold transition hover:brightness-105"
                style={{ backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }}
              >
                打开 GitHub 仓库
              </button>
              <button
                type="button"
                onClick={() => void rpc('app.openDataFolder')}
                className="flex items-center gap-1.5 rounded-xl border border-white/15 bg-white/8 px-4 py-2 text-xs text-white hover:bg-white/15"
              >
                <FolderOpen className="h-3.5 w-3.5" />
                <span>打开启动器数据目录</span>
              </button>
            </div>
            <div className="mt-2 w-full">
              <AppUpdatePanel />
            </div>
          </div>
        )}
      </div>
    </ModalShell>
  );
}
