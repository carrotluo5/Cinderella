export type ServerId = 'cn' | 'bilibili' | 'global';

export interface ServerSummary {
  serverId: ServerId;
  displayName: string;
  shortLabel: string;
  regionCode: string;
  gameRootPath: string;
  launcherRootPath: string;
  launcherExePath: string;
  versionedLauncherExePath: string;
  shippingExePath: string;
  packageVersion: string;
  hotfixVersion: string;
  gameRegion: string;
  gameEnvironment: string;
  installDate: string;
  launchMode: 'direct' | 'official';
  graphicsApi: 'auto' | 'dx11' | 'dx12';
  customLaunchArgs: string;
  customMediaPath: string;
  customMediaUrl: string;
  customMediaType: '' | 'image' | 'video';
  accountSwitchEnabled: boolean;
  defaultAccountId: string;
  deviceUdidOverride: string;
  isInstalled: boolean;
  hasOfficialLauncher: boolean;
  isRunning: boolean;
  canStop: boolean;
  processId: number;
  totalPlaytimeHours: number;
  weekPlaytimeHours: number;
  todayPlaytimeHours: number;
}

export interface DetectedHeSdkAccount {
  source: 'active' | 'cached';
  sdkUidHash: string;
  nickname: string;
  channelName: string;
  gameServerId: string;
  roleId: string;
  userLoginTime: number;
  expireTime: number;
  isExpired: boolean;
  matchedSlotId: string;
  fileName: string;
}

export interface AccountInfo {
  id: string;
  remark: string;
  enabled: boolean;
  isDefault: boolean;
  isActiveNow: boolean;
  hasSnapshot: boolean;
  sdkUidHash: string;
  nickname: string;
  channelName: string;
  gameServerId: string;
  roleId: string;
  userLoginTime: number;
  expireTime: number;
  isExpired: boolean;
  lastCapturedAt: string;
}

export interface AccountState {
  serverId: string;
  enabled: boolean;
  sdkDirExists: boolean;
  hasMasterKey: boolean;
  isGameRunning: boolean;
  defaultAccountId: string;
  activeSlotId: string;
  inspectionError: string;
  activeDetected: DetectedHeSdkAccount | null;
  cachedDetected: DetectedHeSdkAccount[];
  accounts: AccountInfo[];
}

export interface TemplateCarouselItem {
  imageUrl: string;
  link: string;
  sort: number;
}

export interface TemplateNoticeItem {
  title: string;
  date: string;
  link: string;
  kind: string;
}

export interface TemplateSocialItem {
  name: string;
  url: string;
  iconUrl: string;
  qrCodeUrl: string;
}

export interface ServerTemplate {
  serverId: string;
  language: string;
  heroImageUrl: string;
  rechargeUrl: string;
  carousel: TemplateCarouselItem[];
  activities: TemplateNoticeItem[];
  announcements: TemplateNoticeItem[];
  socialLinks: TemplateSocialItem[];
}

export interface DailyPlaytimePoint {
  date: string;
  seconds: number;
}

export interface PlaytimeStats {
  serverId: string;
  todaySeconds: number;
  weekSeconds: number;
  monthSeconds: number;
  totalSeconds: number;
  days: DailyPlaytimePoint[];
}

export interface QuickTool {
  id: string;
  name: string;
  url: string;
  builtIn: boolean;
  visible: boolean;
  iconKey: string;
  customIconUrl: string;
  serverId?: string;
}

export interface UiPreferences {
  selectedServerId: ServerId;
  accentMode: 'server' | 'azure' | 'champagne';
  closeToTray: boolean;
  showTrayIcon: boolean;
  hideToTrayOnLaunch: boolean;
  closeAfterLaunch: boolean;
  lowResourceMode: boolean;
  requireAdminOnStartup: boolean;
  autoRefreshAccountOnExit: boolean;
  useUpdateMirror: boolean;
}

export interface AppInfo {
  name: string;
  displayName: string;
  version: string;
  isElevated: boolean;
  configDir: string;
  logsDir?: string;
}

export interface RpcEventMessage {
  event: string;
  payload: unknown;
}

export interface WebsiteIconProbeResult {
  normalizedUrl: string;
  suggestedName: string;
  iconUrl: string;
  iconPath: string;
  source: string;
}

export interface ImportedToolIconResult {
  iconPath: string;
  iconUrl: string;
}

export interface UpdateMirrorInfo {
  id: string;
  displayName: string;
  prefix: string;
}

export interface AppUpdateInfo {
  currentVersion: string;
  latestVersion: string | null;
  available: boolean;
  releaseUrl: string | null;
  publishedAtUtc: string | null;
  downloadBytes: number;
  sourceName: string;
  usedMirror: boolean;
}
