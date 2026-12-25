import type { AccountState, AppInfo, PlaytimeStats, QuickTool, ServerSummary, ServerTemplate, UiPreferences } from './types';

const previewServers: ServerSummary[] = [
  {
    serverId: 'cn',
    displayName: '白银之城 · 国服',
    shortLabel: '国服',
    regionCode: 'CN',
    gameRootPath: 'D:\\SilverPalaceLauncherCN\\Silver Palace',
    launcherRootPath: 'D:\\SilverPalaceLauncherCN',
    launcherExePath: 'D:\\SilverPalaceLauncherCN\\Launcher.exe',
    versionedLauncherExePath: 'D:\\SilverPalaceLauncherCN\\1.2.8.2416\\SilverPalaceLauncherCN.exe',
    shippingExePath: 'D:\\SilverPalaceLauncherCN\\Silver Palace\\SilverPalace\\Binaries\\Win64\\SilverPalaceClient-Win64-Shipping.exe',
    packageVersion: '1.0.0.0',
    hotfixVersion: '1.0.0.41',
    gameRegion: 'cn_release',
    gameEnvironment: 'Release',
    installDate: '2026-12-11',
    launchMode: 'direct',
    graphicsApi: 'auto',
    customLaunchArgs: '',
    customMediaPath: '',
    customMediaUrl: '',
    customMediaType: '',
    accountSwitchEnabled: true,
    defaultAccountId: '',
    deviceUdidOverride: '',
    isInstalled: true,
    hasOfficialLauncher: true,
    isRunning: false,
    canStop: false,
    processId: 0,
    totalPlaytimeHours: 14.5,
    todayPlaytimeHours: 1.2,
  },
  {
    serverId: 'global',
    displayName: 'Silver Palace · 国际服',
    shortLabel: '国际服',
    regionCode: 'GL',
    gameRootPath: 'D:\\SilverPalaceLauncherGlobal\\Silver Palace',
    launcherRootPath: 'D:\\SilverPalaceLauncherGlobal',
    launcherExePath: 'D:\\SilverPalaceLauncherGlobal\\Launcher.exe',
    versionedLauncherExePath: 'D:\\SilverPalaceLauncherGlobal\\1.2.8.2345\\SilverPalaceLauncherGlobal.exe',
    shippingExePath: 'D:\\SilverPalaceLauncherGlobal\\Silver Palace\\SilverPalace\\Binaries\\Win64\\SilverPalaceClient-Win64-Shipping.exe',
    packageVersion: '1.0.1.0',
    hotfixVersion: '1.0.1.0',
    gameRegion: 'glb_release',
    gameEnvironment: 'Release',
    installDate: '2026-12-23',
    launchMode: 'direct',
    graphicsApi: 'auto',
    customLaunchArgs: '',
    customMediaPath: '',
    customMediaUrl: '',
    customMediaType: '',
    accountSwitchEnabled: true,
    defaultAccountId: '',
    deviceUdidOverride: '',
    isInstalled: true,
    hasOfficialLauncher: true,
    isRunning: false,
    canStop: false,
    processId: 0,
    totalPlaytimeHours: 0,
    todayPlaytimeHours: 0,
  },
];

let previewSettings: UiPreferences = {
  selectedServerId: 'cn',
  accentMode: 'server',
  closeToTray: false,
  showTrayIcon: true,
  lowResourceMode: false,
  requireAdminOnStartup: false,
  autoRefreshAccountOnExit: true,
};

let previewTools: QuickTool[] = [
  { id: 'sp-cn-site', name: '国服官网', url: 'https://silverpalace.leyuansu.com/', builtIn: true, visible: true, iconKey: 'site', customIconUrl: '', serverId: 'cn' },
  { id: 'sp-cn-pay', name: '国服充值中心', url: 'https://pay.leyuansu.com/store/silver/index#/', builtIn: true, visible: true, iconKey: 'store', customIconUrl: '', serverId: 'cn' },
  { id: 'sp-global-site', name: '国际服官网', url: 'https://silverpalace.elementagames.com/', builtIn: true, visible: true, iconKey: 'site', customIconUrl: '', serverId: 'global' },
  { id: 'sp-global-pay', name: '国际服商店', url: 'https://store.elementagames.com/store/silver/index#/', builtIn: true, visible: true, iconKey: 'store', customIconUrl: '', serverId: 'global' },
  { id: 'sp-bwg-wiki', name: 'B站 Wiki', url: 'https://wiki.biligame.com/silverpalace/', builtIn: true, visible: true, iconKey: 'wiki', customIconUrl: '', serverId: '' },
];

export async function handlePreviewRpc(method: string, params?: Record<string, unknown>): Promise<unknown> {
  if (method === 'app.getInfo') {
    const info: AppInfo = {
      name: 'Cinderella',
      displayName: 'Cinderella',
      version: __CINDERELLA_VERSION__,
      isElevated: false,
      configDir: '%LocalAppData%\\Cinderella',
    };
    return info;
  }
  if (method === 'servers.list' || method === 'servers.rescan') return previewServers;
  if (method === 'settings.get') return previewSettings;
  if (method === 'settings.update') {
    previewSettings = { ...previewSettings, ...(params ?? {}) } as UiPreferences;
    return previewSettings;
  }
  if (method === 'tools.list') return previewTools;
  if (method === 'tools.reorder') {
    const ids = (params?.orderedIds as string[]) ?? [];
    const map = new Map(previewTools.map((t) => [t.id, t]));
    const next: QuickTool[] = [];
    for (const id of ids) {
      const item = map.get(id);
      if (item) { next.push(item); map.delete(id); }
    }
    previewTools = [...next, ...map.values()];
    return previewTools;
  }
  if (method === 'notices.getTemplate') {
    const tpl: ServerTemplate = {
      serverId: String(params?.serverId ?? 'cn'),
      language: 'zh_CN',
      heroImageUrl: '',
      rechargeUrl: '',
      carousel: [],
      activities: [
        { title: '「侦探行令」预览条目', date: '12/14', link: 'https://silverpalace.leyuansu.com/', kind: '活动' },
        { title: '「拾星入夜」活动说明（预览）', date: '12/14', link: 'https://silverpalace.leyuansu.com/', kind: '活动' },
      ],
      announcements: [
        { title: '浏览器预览模式 — 启动桌面宿主以读取本地官方模板', date: '12/25', link: '', kind: '公告' },
      ],
      socialLinks: [],
    };
    return tpl;
  }
  if (method === 'accounts.getState') {
    const isCn = params?.serverId !== 'global';
    const state: AccountState = {
      serverId: isCn ? 'cn' : 'global',
      enabled: true,
      sdkDirExists: true,
      hasMasterKey: true,
      isGameRunning: false,
      defaultAccountId: isCn ? 'A100001' : '',
      activeSlotId: isCn ? 'A100001' : '',
      inspectionError: '',
      activeDetected: isCn ? {
        source: 'active',
        sdkUidHash: 'FD7BA1CED5DA0001',
        nickname: '雾宁（预览主号）',
        channelName: 'mobile',
        gameServerId: '975',
        roleId: '1000000001',
        userLoginTime: Math.floor(Date.now() / 1000) - 3600,
        expireTime: Date.now() + 86400000 * 25,
        isExpired: false,
        matchedSlotId: 'A100001',
        fileName: 'HeSDK',
      } : null,
      cachedDetected: isCn ? [{
        source: 'cached',
        sdkUidHash: 'E19FD7E6B4CE0002',
        nickname: '海基（预览二号）',
        channelName: 'mobile',
        gameServerId: '975',
        roleId: '',
        userLoginTime: Math.floor(Date.now() / 1000) - 18000,
        expireTime: Date.now() + 86400000 * 24,
        isExpired: false,
        matchedSlotId: '',
        fileName: 'cached.u',
      }] : [],
      accounts: isCn ? [{
        id: 'A100001',
        remark: '主号',
        enabled: true,
        isDefault: true,
        isActiveNow: true,
        hasSnapshot: true,
        sdkUidHash: 'FD7BA1CED5DA0001',
        nickname: '雾宁（预览主号）',
        channelName: 'mobile',
        gameServerId: '975',
        roleId: '1000000001',
        userLoginTime: Math.floor(Date.now() / 1000) - 3600,
        expireTime: Date.now() + 86400000 * 25,
        isExpired: false,
        lastCapturedAt: '2026-12-25 18:00:00',
      }] : [],
    };
    return state;
  }
  if (method === 'playtime.getStats') {
    const days = Number(params?.rangeDays ?? 7) <= 7 ? 7 : 30;
    const stats: PlaytimeStats = {
      serverId: String(params?.serverId ?? 'cn'),
      todaySeconds: 4320,
      weekSeconds: 18600,
      monthSeconds: 52200,
      totalSeconds: 52200,
      days: Array.from({ length: days }, (_, i) => ({
        date: `2026-12-${String(Math.max(1, 25 - (days - 1 - i))).padStart(2, '0')}`,
        seconds: (i % 3 + 1) * 1800,
      })),
    };
    return stats;
  }
  if (method === 'logs.get') return { text: '[INFO] Cinderella browser preview mode.', revision: 1 };
  return { ok: true };
}
