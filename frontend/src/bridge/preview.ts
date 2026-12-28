import type { AccountState, AppInfo, PlaytimeStats, QuickTool, ServerSummary, ServerTemplate, UiPreferences } from './types';
import { matchesServerScope } from '../utils/toolIcons';

const previewServers: ServerSummary[] = [
  {
    serverId: 'cn',
    displayName: '白银之城 · 国服',
    shortLabel: '官服',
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
    weekPlaytimeHours: 3.3,
    todayPlaytimeHours: 1.2,
  },
  {
    serverId: 'bilibili',
    displayName: '白银之城 · B服',
    shortLabel: 'B服',
    regionCode: 'BILI',
    gameRootPath: 'D:\\SilverPalaceLauncherBilibili\\Game\\Silver Palace BiliBili',
    launcherRootPath: 'D:\\SilverPalaceLauncherBilibili',
    launcherExePath: 'D:\\SilverPalaceLauncherBilibili\\Launcher.exe',
    versionedLauncherExePath: 'D:\\SilverPalaceLauncherBilibili\\1.2.8.2417\\SilverPalaceLauncherCN.exe',
    shippingExePath: 'D:\\SilverPalaceLauncherBilibili\\Game\\Silver Palace BiliBili\\SilverPalace\\Binaries\\Win64\\SilverPalaceClient-Win64-Shipping.exe',
    packageVersion: '1.0.0.0',
    hotfixVersion: '1.0.0.41',
    gameRegion: 'cn_release',
    gameEnvironment: 'Release',
    installDate: '2026-12-28',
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
    totalPlaytimeHours: 0.6,
    weekPlaytimeHours: 0.6,
    todayPlaytimeHours: 0.6,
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
    weekPlaytimeHours: 0,
    todayPlaytimeHours: 0,
  },
];

let previewSettings: UiPreferences = {
  selectedServerId: 'cn',
  accentMode: 'server',
  closeToTray: false,
  showTrayIcon: true,
  hideToTrayOnLaunch: false,
  closeAfterLaunch: false,
  lowResourceMode: false,
  requireAdminOnStartup: false,
  autoRefreshAccountOnExit: true,
  useUpdateMirror: true,
};

let previewTools: QuickTool[] = [
  { id: 'sp-cn-site', name: '国服官网', url: 'https://silverpalace.leyuansu.com/', builtIn: true, visible: true, iconKey: 'official-site', customIconUrl: '', serverId: 'cn,bilibili' },
  { id: 'sp-global-site', name: '国际服官网', url: 'https://silverpalace.elementagames.com/', builtIn: true, visible: true, iconKey: 'official-site', customIconUrl: '', serverId: 'global' },
  { id: 'sp-prydwen', name: 'Prydwen 攻略库', url: 'https://www.prydwen.gg/silver-palace/', builtIn: true, visible: true, iconKey: 'prydwen', customIconUrl: '', serverId: 'global' },
  { id: 'sp-wiki', name: '白银之城 Wiki', url: 'https://sp.csxylic.com/', builtIn: true, visible: true, iconKey: 'spwiki', customIconUrl: '', serverId: '' },
  { id: 'sp-gucia-map', name: 'Gucia 互动地图', url: 'https://gucia-library.pages.dev/', builtIn: true, visible: true, iconKey: 'gucia-map', customIconUrl: '', serverId: 'cn,bilibili' },
  { id: 'sp-tooltip-map', name: 'Tooltip 互动地图', url: 'https://tooltip.gg/silver-palace/map/', builtIn: true, visible: true, iconKey: 'tooltip-map', customIconUrl: '', serverId: 'global' },
];

export async function handlePreviewRpc(method: string, params?: Record<string, unknown>): Promise<unknown> {
  if (method === 'app.getInfo') {
    const info: AppInfo = {
      name: 'Cinderella',
      displayName: 'Cinderella',
      version: __CINDERELLA_VERSION__,
      isElevated: false,
      configDir: '%LocalAppData%\\Cinderella',
      logsDir: '%LocalAppData%\\Cinderella\\logs',
    };
    return info;
  }
  if (method === 'app.getUpdateMirrors') {
    return [
      { id: 'gh-proxy-com', displayName: 'gh-proxy.com 镜像', prefix: 'https://gh-proxy.com/' },
      { id: 'hk-gh-proxy', displayName: 'hk.gh-proxy.org 镜像', prefix: 'https://hk.gh-proxy.org/' },
      { id: 'gh-proxy-org', displayName: 'gh-proxy.org 镜像', prefix: 'https://gh-proxy.org/' },
      { id: 'ghproxy-net', displayName: 'ghproxy.net 镜像', prefix: 'https://ghproxy.net/' },
      { id: 'ghfast-top', displayName: 'ghfast.top 镜像', prefix: 'https://ghfast.top/' },
    ];
  }
  if (method === 'app.checkUpdate' || method === 'app.prepareUpdate') {
    return {
      currentVersion: __CINDERELLA_VERSION__,
      latestVersion: __CINDERELLA_VERSION__,
      available: false,
      releaseUrl: 'https://github.com/carrotluo5/Cinderella/releases',
      publishedAtUtc: null,
      downloadBytes: 0,
      sourceName: previewSettings.useUpdateMirror ? 'gh-proxy.com 镜像' : 'GitHub 直连',
      usedMirror: previewSettings.useUpdateMirror,
    };
  }
  if (method === 'app.installUpdate') return { ok: true };
  if (method === 'servers.list' || method === 'servers.rescan') return previewServers;
  if (method === 'settings.get') return previewSettings;
  if (method === 'settings.update') {
    previewSettings = { ...previewSettings, ...(params ?? {}) } as UiPreferences;
    return previewSettings;
  }
  if (method === 'tools.list') return previewTools;
  if (method === 'tools.probeWebsite') {
    const raw = String(params?.url ?? '').trim();
    const normalizedUrl = raw.includes('://') ? raw : `https://${raw}`;
    let host = raw;
    try { host = new URL(normalizedUrl).hostname.replace(/^www\./i, ''); } catch { /* ignore */ }
    return { normalizedUrl, suggestedName: host, iconUrl: '', iconPath: '', source: 'none' };
  }
  if (method === 'tools.pickAndImportIcon') return null;
  if (method === 'tools.add') {
    const raw = String(params?.url ?? '').trim();
    const url = raw.includes('://') ? raw : `https://${raw}`;
    const entry: QuickTool = {
      id: `tool-${Date.now().toString(36)}`,
      name: String(params?.name ?? raw).trim(),
      url,
      builtIn: false,
      visible: true,
      iconKey: 'link',
      customIconUrl: '',
      serverId: String(params?.serverId ?? ''),
    };
    previewTools = [...previewTools, entry];
    return previewTools;
  }
  if (method === 'tools.setVisible') {
    const id = String(params?.id ?? '');
    const visible = Boolean(params?.visible);
    const insertIndex = typeof params?.insertIndex === 'number' ? params.insertIndex : undefined;
    const serverId = String(params?.serverId ?? '');
    const target = previewTools.find((t) => t.id === id);
    if (target) {
      target.visible = visible;
      if (visible && insertIndex !== undefined) {
        const rest = previewTools.filter((t) => t.id !== id);
        const peers = rest.filter((t) => t.visible && matchesServerScope(t.serverId, serverId));
        if (peers.length === 0) {
          previewTools = [...rest, target];
        } else {
          const slot = Math.max(0, Math.min(peers.length, insertIndex));
          if (slot === peers.length) {
            const afterIdx = rest.indexOf(peers[peers.length - 1]) + 1;
            rest.splice(afterIdx, 0, target);
          } else {
            const beforeIdx = rest.indexOf(peers[slot]);
            rest.splice(beforeIdx, 0, target);
          }
          previewTools = rest;
        }
      }
    }
    return [...previewTools];
  }
  if (method === 'tools.delete') {
    const id = String(params?.id ?? '');
    previewTools = previewTools.filter((t) => t.id !== id || t.builtIn);
    return previewTools;
  }
  if (method === 'tools.refreshIcon') return previewTools;
  if (method === 'tools.reset') {
    const serverId = String(params?.serverId ?? '');
    previewTools = previewTools.map((t) =>
      t.builtIn && matchesServerScope(t.serverId, serverId) ? { ...t, visible: true } : t,
    );
    return previewTools;
  }
  if (method === 'tools.reorder') {
    const ids = (params?.orderedIds as string[]) ?? [];
    const byId = new Map(previewTools.map((t) => [t.id, t]));
    const orderedSubset: QuickTool[] = [];
    const subsetSet = new Set<string>();
    for (const id of ids) {
      const item = byId.get(id);
      if (item && !subsetSet.has(id)) {
        subsetSet.add(id);
        orderedSubset.push(item);
      }
    }
    const next = [...previewTools];
    let idx = 0;
    for (let i = 0; i < next.length && idx < orderedSubset.length; i++) {
      if (subsetSet.has(next[i].id)) next[i] = orderedSubset[idx++];
    }
    previewTools = next;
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
    const reqId = String(params?.serverId ?? 'cn');
    const isCn = reqId === 'cn';
    const isBili = reqId === 'bilibili';
    const state: AccountState = {
      serverId: reqId,
      enabled: true,
      sdkDirExists: true,
      hasMasterKey: true,
      isGameRunning: false,
      defaultAccountId: isCn || isBili ? 'A100001' : '',
      activeSlotId: isCn || isBili ? 'A100001' : '',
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
      } : isBili ? {
        source: 'active',
        sdkUidHash: 'B111000000000001',
        nickname: 'B站预览账号',
        channelName: 'bilibili',
        gameServerId: '975',
        roleId: '1000000002',
        userLoginTime: Math.floor(Date.now() / 1000) - 1800,
        expireTime: 0,
        isExpired: false,
        matchedSlotId: 'A100001',
        fileName: 'account.db',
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
      }] : isBili ? [{
        id: 'A100001',
        remark: 'B服主号',
        enabled: true,
        isDefault: true,
        isActiveNow: true,
        hasSnapshot: true,
        sdkUidHash: 'B111000000000001',
        nickname: 'B站预览账号',
        channelName: 'bilibili',
        gameServerId: '975',
        roleId: '1000000002',
        userLoginTime: Math.floor(Date.now() / 1000) - 1800,
        expireTime: 0,
        isExpired: false,
        lastCapturedAt: '2026-12-28 16:00:00',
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
  if (method === 'window.relaunchAsAdmin') return { ok: true };
  if (method === 'logs.get') return { text: '[INFO] Cinderella browser preview mode.', revision: 1 };
  return { ok: true };
}
