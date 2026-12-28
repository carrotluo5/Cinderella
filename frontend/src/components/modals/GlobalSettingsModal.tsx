import { useEffect, useState } from 'react';
import {
  AccentSwatchGrid,
  closeActionToPatch,
  LogsViewer,
  postLaunchActionToPatch,
  resolvePostLaunchAction,
  SettingsActionRow,
  SettingsGroup,
  SettingsModalLayout,
  SettingsSegmented,
  SettingsToggle,
  trayVisibilityToPatch,
  type CloseWindowAction,
  type PostLaunchAction,
  type SettingsTabSpec,
} from '@launcher-kit/ui';
import {
  ExternalLink,
  FolderOpen,
  Info,
  Palette,
  ScrollText,
  Settings,
  ShieldAlert,
} from 'lucide-react';
import { rpc } from '../../bridge/client';
import { useLauncherStore, type GlobalSettingsTab } from '../../store/useLauncherStore';
import { AppUpdatePanel } from '../AppUpdatePanel';
import { CinderellaAvatar } from '../CinderellaAvatar';

const TABS: SettingsTabSpec<GlobalSettingsTab>[] = [
  { id: 'general', label: '常规设置', icon: Settings },
  { id: 'appearance', label: '视觉与外观', icon: Palette },
  { id: 'logs', label: '运行日志', icon: ScrollText },
  { id: 'about', label: '关于项目', icon: Info },
];

const POST_LAUNCH_OPTIONS: ReadonlyArray<{
  value: PostLaunchAction;
  label: string;
  description: string;
}> = [
  {
    value: 'keep',
    label: '保持窗口',
    description: '启动游戏后保留启动器窗口，继续计时并支持退出后自动刷新账号快照。',
  },
  {
    value: 'tray',
    label: '隐藏至托盘',
    description: '启动游戏后隐藏至系统托盘，游戏退出后自动恢复（自动开启托盘图标）。',
  },
  {
    value: 'close',
    label: '退出启动器',
    description: '启动游戏后退出启动器，退出后将停止本地时长统计与自动快照刷新。',
  },
];

const CLOSE_OPTIONS: ReadonlyArray<{
  value: CloseWindowAction;
  label: string;
  description: string;
}> = [
  {
    value: 'exit',
    label: '直接退出',
    description: '点击关闭按钮时直接退出启动器。',
  },
  {
    value: 'tray',
    label: '最小化到托盘',
    description: '点击关闭按钮时隐藏至系统托盘继续驻留（自动开启托盘图标）。',
  },
];

const ACCENT_OPTIONS = [
  {
    id: 'server' as const,
    label: '跟随当前区服',
    description: '官服苍蓝 / B服粉樱 / 国际服香槟金',
    swatch: 'linear-gradient(135deg,#84BDF7,#FB7299,#E8D5A3)',
  },
  {
    id: 'azure' as const,
    label: '固定厄什栗苍蓝',
    description: '#84BDF7 蓝色助手形态色调',
    swatch: '#84BDF7',
  },
  {
    id: 'champagne' as const,
    label: '固定白银香槟金',
    description: '#E8D5A3 维多利亚怀表色调',
    swatch: '#E8D5A3',
  },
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
  const showError = (err: unknown) =>
    pushToast('error', err instanceof Error ? err.message : String(err));

  const fetchLogs = () => {
    void rpc<{ text: string }>('logs.get', { maxLines: 300 })
      .then((res) => setLogsText(res.text || '（暂无日志）'))
      .catch(showError);
  };

  useEffect(() => {
    if (tab !== 'logs') return;
    fetchLogs();
  }, [tab]);

  if (!settings) return null;

  const postLaunch = resolvePostLaunchAction(
    Boolean(settings.hideToTrayOnLaunch),
    Boolean(settings.closeAfterLaunch),
  );
  const closeAction: CloseWindowAction = settings.closeToTray ? 'tray' : 'exit';
  const dirBtnClass =
    'flex items-center gap-1.5 rounded-lg border border-white/12 bg-white/[0.05] px-2.5 py-1.5 text-xs text-zinc-200 transition hover:bg-white/12';

  return (
    <SettingsModalLayout
      title="设置"
      widthClass="w-[860px]"
      tabs={TABS}
      activeTab={tab}
      onSelectTab={(next) => openModal('globalSettings', next)}
      onClose={closeModal}
    >
      {tab === 'general' && (
        <div className="flex flex-col gap-3.5">
          <SettingsGroup title="游戏与账号运行">
            <SettingsToggle
              title="游戏退出后自动刷新账号快照"
              description="若当前客户端活跃账号已绑定到槽位，退出游戏时自动同步最新登录态。"
              checked={settings.autoRefreshAccountOnExit}
              onChange={(v) => void updateSettings({ autoRefreshAccountOnExit: v }).catch(showError)}
            />
            <SettingsToggle
              title="游戏运行时低资源模式"
              description="切出启动器时暂停视频和轮播，最小化后尝试挂起页面。计时继续。"
              checked={settings.lowResourceMode}
              onChange={(v) => void updateSettings({ lowResourceMode: v }).catch(showError)}
            />
          </SettingsGroup>

          <SettingsGroup title="窗口、托盘与权限">
            <SettingsSegmented
              title="启动游戏后"
              value={postLaunch}
              options={POST_LAUNCH_OPTIONS}
              onChange={(action) => void updateSettings(postLaunchActionToPatch(action)).catch(showError)}
            />
            <SettingsSegmented
              title="点击关闭按钮"
              value={closeAction}
              options={CLOSE_OPTIONS}
              onChange={(action) => {
                const patch = closeActionToPatch(action);
                void updateSettings({
                  closeToTray: patch.minimizeToTray,
                  ...(patch.showTrayIcon !== undefined ? { showTrayIcon: patch.showTrayIcon } : {}),
                }).catch(showError);
              }}
            />
            <SettingsToggle
              title="显示系统托盘图标"
              description="关闭托盘图标时，将同步取消最小化到托盘与启动后隐藏至托盘。"
              checked={settings.showTrayIcon}
              onChange={(v) => {
                const patch = trayVisibilityToPatch(v);
                void updateSettings({
                  showTrayIcon: patch.showTrayIcon,
                  ...(patch.minimizeToTray !== undefined ? { closeToTray: patch.minimizeToTray } : {}),
                  ...(patch.hideToTrayOnLaunch !== undefined
                    ? { hideToTrayOnLaunch: patch.hideToTrayOnLaunch }
                    : {}),
                }).catch(showError);
              }}
            />
            <SettingsToggle
              title="启动时请求管理员权限 (UAC)"
              checked={settings.requireAdminOnStartup}
              onChange={(v) => void updateSettings({ requireAdminOnStartup: v }).catch(showError)}
              badge={appInfo?.isElevated ? '已提权 · 重启生效' : '重启生效'}
              badgeTone={appInfo?.isElevated ? 'success' : 'neutral'}
              description="如遇游戏进程提权导致无法读取或结束进程可开启。"
              action={
                !appInfo?.isElevated ? (
                  <button
                    type="button"
                    onClick={() => void rpc('window.relaunchAsAdmin').catch(showError)}
                    className="flex items-center gap-1 whitespace-nowrap rounded-lg border border-amber-400/30 bg-amber-400/12 px-2.5 py-1 text-[11px] font-medium text-amber-200 transition hover:bg-amber-400/22"
                  >
                    <ShieldAlert className="h-3 w-3" />
                    <span>以管理员重启</span>
                  </button>
                ) : undefined
              }
            />
          </SettingsGroup>

          <SettingsGroup title="本地数据与目录">
            <SettingsActionRow
              title="配置与快照目录"
              description={appInfo?.configDir || '%LocalAppData%\\Cinderella'}
              monospace
              actions={
                <button
                  type="button"
                  onClick={() => void rpc('app.openDataFolder').catch(showError)}
                  className={dirBtnClass}
                >
                  <FolderOpen className="h-3.5 w-3.5" />
                  <span>打开目录</span>
                </button>
              }
            />
          </SettingsGroup>
        </div>
      )}

      {tab === 'appearance' && (
        <div className="flex flex-col gap-3.5">
          <AccentSwatchGrid
            value={settings.accentMode}
            options={ACCENT_OPTIONS}
            onChange={(mode) => void updateSettings({ accentMode: mode }).catch(showError)}
          />
        </div>
      )}

      {tab === 'logs' && (
        <LogsViewer
          logsDir={appInfo?.logsDir}
          logsText={logsText}
          emptyText="（暂无日志）"
          onRefresh={fetchLogs}
          onCopy={() => {
            void navigator.clipboard.writeText(logsText)
              .then(() => pushToast('success', '日志已复制到剪贴板。'))
              .catch(showError);
          }}
          onClear={() => {
            void rpc('logs.clear')
              .then(() => setLogsText('（暂无日志）'))
              .then(() => pushToast('info', '已清空运行日志。'))
              .catch(showError);
          }}
          onOpenDir={() => void rpc('logs.openFolder').catch(showError)}
        />
      )}

      {tab === 'about' && (
        <div className="flex flex-col gap-3.5 text-xs leading-relaxed text-zinc-300">
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-white/10 bg-white/[0.03] px-4 py-3.5">
            <div className="flex min-w-0 items-center gap-3">
              <CinderellaAvatar className="h-11 w-11 shrink-0" />
              <div className="min-w-0">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="text-base font-bold text-white">Cinderella</span>
                  <span className="rounded-md bg-white/8 px-2 py-0.5 font-mono-tech text-[11px] text-zinc-200">
                    v{appInfo?.version ?? __CINDERELLA_VERSION__}
                  </span>
                  <span className="rounded-md bg-white/8 px-2 py-0.5 font-mono-tech text-[11px] text-zinc-400">
                    Apache-2.0
                  </span>
                </div>
                <p className="mt-0.5 truncate text-[11px] text-zinc-400">
                  《白银之城》三服管理与多账号快照切换启动器（快照受 DPAPI 保护）
                </p>
              </div>
            </div>

            <div className="flex shrink-0 items-center gap-2">
              <button
                type="button"
                onClick={() =>
                  void rpc('app.openExternal', {
                    url: 'https://github.com/carrotluo5/Cinderella',
                  }).catch(showError)
                }
                className="flex items-center gap-1 rounded-lg border border-white/12 bg-white/[0.05] px-2.5 py-1.5 text-xs text-zinc-200 transition hover:bg-white/12"
              >
                <ExternalLink className="h-3.5 w-3.5" />
                <span>GitHub</span>
              </button>
              <button
                type="button"
                onClick={() => void rpc('app.openDataFolder').catch(showError)}
                className="flex items-center gap-1 rounded-lg border border-white/12 bg-white/[0.05] px-2.5 py-1.5 text-xs text-zinc-200 transition hover:bg-white/12"
              >
                <FolderOpen className="h-3.5 w-3.5" />
                <span>数据目录</span>
              </button>
            </div>
          </div>

          <AppUpdatePanel />

          <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-white/10 bg-white/[0.025] px-4 py-3">
            <div className="font-semibold text-white">致谢</div>
            <div className="flex flex-wrap gap-4">
              <button
                type="button"
                onClick={() =>
                  void rpc('app.openExternal', {
                    url: 'https://github.com/carrotluo5/TalosLauncher',
                  }).catch(showError)
                }
                className="flex items-center gap-1 text-sky-300 hover:underline"
              >
                <span>TalosLauncher</span>
                <ExternalLink className="h-3 w-3" />
              </button>
              <button
                type="button"
                onClick={() =>
                  void rpc('app.openExternal', {
                    url: 'https://github.com/lTinchl/Xel-Launcher',
                  }).catch(showError)
                }
                className="flex items-center gap-1 text-sky-300 hover:underline"
              >
                <span>Xel-Launcher</span>
                <ExternalLink className="h-3 w-3" />
              </button>
              <button
                type="button"
                onClick={() =>
                  void rpc('app.openExternal', {
                    url: 'https://github.com/carrotluo5/LauncherKit',
                  }).catch(showError)
                }
                className="flex items-center gap-1 text-sky-300 hover:underline"
              >
                <span>LauncherKit</span>
                <ExternalLink className="h-3 w-3" />
              </button>
            </div>
          </div>
        </div>
      )}
    </SettingsModalLayout>
  );
}
