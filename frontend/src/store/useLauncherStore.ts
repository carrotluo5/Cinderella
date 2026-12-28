import { create } from 'zustand';
import type { AppUpdateSummary } from '@launcher-kit/ui';
import { onBridgeEvent, rpc } from '../bridge/client';
import type {
  AccountState,
  AppInfo,
  QuickTool,
  ServerId,
  ServerSummary,
  ServerTemplate,
  UiPreferences,
} from '../bridge/types';
import { applyThemeCssVars, resolveThemeTokens } from '../theme/serverThemes';

export type ModalKind =
  | null
  | 'accounts'
  | 'serverSettings'
  | 'globalSettings'
  | 'playtime'
  | 'manageTools';

export type GlobalSettingsTab = 'general' | 'appearance' | 'logs' | 'about';

export interface ToastItem {
  id: number;
  kind: 'info' | 'success' | 'error';
  message: string;
}

interface LauncherStore {
  booted: boolean;
  bootError: string;
  appInfo: AppInfo | null;
  servers: ServerSummary[];
  selectedServerId: ServerId;
  settings: UiPreferences | null;
  tools: QuickTool[];
  templates: Record<string, ServerTemplate>;
  accounts: Record<string, AccountState>;
  selectedAccountIds: Record<string, string>;
  modal: ModalKind;
  globalSettingsTab: GlobalSettingsTab;
  launchBusy: Record<string, boolean>;
  stopBusy: Record<string, boolean>;
  availableUpdate: AppUpdateSummary | null;
  toasts: ToastItem[];

  bootstrap: () => Promise<void>;
  selectServer: (serverId: ServerId) => Promise<void>;
  refreshServers: (rescan?: boolean) => Promise<void>;
  loadTemplate: (serverId: ServerId) => Promise<void>;
  loadAccounts: (serverId: ServerId) => Promise<AccountState>;
  loadTools: () => Promise<void>;
  updateSettings: (patch: Partial<UiPreferences>) => Promise<void>;
  updateServerSettings: (serverId: ServerId, patch: Record<string, unknown>) => Promise<ServerSummary>;
  setSelectedAccountId: (serverId: ServerId, accountId: string) => void;
  launchServer: (serverId: ServerId, accountId?: string) => Promise<void>;
  stopServer: (serverId: ServerId) => Promise<void>;
  openOfficialLauncher: (serverId: ServerId) => Promise<void>;
  openModal: (kind: ModalKind, tab?: GlobalSettingsTab) => void;
  closeModal: () => void;
  setAvailableUpdate: (info: AppUpdateSummary | null) => void;
  pushToast: (kind: ToastItem['kind'], message: string) => void;
  dismissToast: (id: number) => void;
}

let toastSeq = 0;
let unsubEvents: (() => void) | null = null;

function applyThemeFor(settings: UiPreferences | null, serverId: string) {
  applyThemeCssVars(resolveThemeTokens(settings?.accentMode, serverId));
}

export function resolveEffectiveAccountId(state: AccountState | undefined, selected: string | undefined): string {
  if (!state) return '';
  const valid = state.accounts.filter((a) => a.enabled && a.hasSnapshot);
  if (selected && valid.some((a) => a.id === selected)) return selected;
  if (state.defaultAccountId && valid.some((a) => a.id === state.defaultAccountId)) return state.defaultAccountId;
  return valid[0]?.id ?? '';
}

export const useLauncherStore = create<LauncherStore>((set, get) => ({
  booted: false,
  bootError: '',
  appInfo: null,
  servers: [],
  selectedServerId: 'cn',
  settings: null,
  tools: [],
  templates: {},
  accounts: {},
  selectedAccountIds: {},
  modal: null,
  globalSettingsTab: 'general',
  launchBusy: {},
  stopBusy: {},
  availableUpdate: null,
  toasts: [],

  bootstrap: async () => {
    try {
      const [appInfo, servers, settings, tools] = await Promise.all([
        rpc<AppInfo>('app.getInfo'),
        rpc<ServerSummary[]>('servers.list'),
        rpc<UiPreferences>('settings.get'),
        rpc<QuickTool[]>('tools.list'),
      ]);

      const initialServer: ServerId =
        settings.selectedServerId === 'global' || settings.selectedServerId === 'bilibili'
          ? settings.selectedServerId
          : 'cn';
      applyThemeFor(settings, initialServer);

      set({
        booted: true,
        bootError: '',
        appInfo,
        servers,
        settings,
        tools,
        selectedServerId: initialServer,
      });

      if (!unsubEvents) {
        unsubEvents = onBridgeEvent((msg) => {
          if (msg.event === 'server.statusChanged' || msg.event === 'playtime.changed') {
            void get().refreshServers(false);
          } else if (msg.event === 'accounts.changed') {
            const p = msg.payload as { serverId?: ServerId };
            if (p?.serverId) void get().loadAccounts(p.serverId);
          } else if (msg.event === 'app.openModal') {
            const p = msg.payload as { kind?: ModalKind };
            if (p?.kind) get().openModal(p.kind);
          }
        });
      }

      // Warm templates & accounts for all three servers concurrently (non-blocking).
      void Promise.allSettled([
        get().loadTemplate('cn'),
        get().loadTemplate('bilibili'),
        get().loadTemplate('global'),
        get().loadAccounts('cn'),
        get().loadAccounts('bilibili'),
        get().loadAccounts('global'),
      ]);
    } catch (err) {
      set({
        booted: true,
        bootError: err instanceof Error ? err.message : String(err),
      });
    }
  },

  selectServer: async (serverId) => {
    set({ selectedServerId: serverId });
    applyThemeFor(get().settings, serverId);
    void get().loadTemplate(serverId);
    void get().loadAccounts(serverId);
    void rpc('settings.update', { selectedServerId: serverId }).catch(() => {});
  },

  refreshServers: async (rescan = false) => {
    const list = await rpc<ServerSummary[]>(rescan ? 'servers.rescan' : 'servers.list');
    set({ servers: list });
    if (rescan) get().pushToast('success', '已完成本机客户端重新扫描。');
  },

  loadTemplate: async (serverId) => {
    try {
      const tpl = await rpc<ServerTemplate>('notices.getTemplate', { serverId });
      set((s) => ({ templates: { ...s.templates, [serverId]: tpl } }));
    } catch {
      // Missing local template is fine.
    }
  },

  loadAccounts: async (serverId) => {
    const state = await rpc<AccountState>('accounts.getState', { serverId });
    set((s) => ({ accounts: { ...s.accounts, [serverId]: state } }));
    return state;
  },

  loadTools: async () => {
    const tools = await rpc<QuickTool[]>('tools.list');
    set({ tools });
  },

  updateSettings: async (patch) => {
    const next = await rpc<UiPreferences>('settings.update', patch as Record<string, unknown>);
    set({ settings: next });
    applyThemeFor(next, get().selectedServerId);
  },

  updateServerSettings: async (serverId, patch) => {
    const updated = await rpc<ServerSummary>('servers.updateSettings', { serverId, ...patch });
    set((s) => ({
      servers: s.servers.map((item) => (item.serverId === serverId ? updated : item)),
    }));
    void get().loadAccounts(serverId);
    return updated;
  },

  setSelectedAccountId: (serverId, accountId) => {
    set((s) => ({ selectedAccountIds: { ...s.selectedAccountIds, [serverId]: accountId } }));
  },

  launchServer: async (serverId, accountId) => {
    if (get().launchBusy[serverId]) return;
    set((s) => ({ launchBusy: { ...s.launchBusy, [serverId]: true } }));
    try {
      const effectiveAccId = accountId ?? resolveEffectiveAccountId(get().accounts[serverId], get().selectedAccountIds[serverId]);
      const updated = await rpc<ServerSummary>('servers.launch', {
        serverId,
        accountId: effectiveAccId || undefined,
      });
      set((s) => ({
        servers: s.servers.map((item) => (item.serverId === serverId ? updated : item)),
      }));
      void get().loadAccounts(serverId);
      get().pushToast(
        'success',
        effectiveAccId ? `已应用账号快照并启动${updated.shortLabel}。` : `正在启动${updated.shortLabel}...`,
      );
    } catch (err) {
      get().pushToast('error', err instanceof Error ? err.message : String(err));
    } finally {
      set((s) => ({ launchBusy: { ...s.launchBusy, [serverId]: false } }));
    }
  },

  stopServer: async (serverId) => {
    if (get().stopBusy[serverId]) return;
    set((s) => ({ stopBusy: { ...s.stopBusy, [serverId]: true } }));
    try {
      const res = await rpc<{ stopped: boolean; server: ServerSummary }>('servers.stop', { serverId });
      set((s) => ({
        servers: s.servers.map((item) => (item.serverId === serverId ? res.server : item)),
      }));
      get().pushToast(res.stopped ? 'info' : 'error', res.stopped ? `已结束${res.server.shortLabel}进程。` : '未找到运行中的游戏进程。');
    } catch (err) {
      get().pushToast('error', err instanceof Error ? err.message : String(err));
    } finally {
      set((s) => ({ stopBusy: { ...s.stopBusy, [serverId]: false } }));
    }
  },

  openOfficialLauncher: async (serverId) => {
    try {
      await rpc('servers.openOfficialLauncher', { serverId });
      get().pushToast('info', '已唤起官方启动器（可用于更新或修复游戏）。');
    } catch (err) {
      get().pushToast('error', err instanceof Error ? err.message : String(err));
    }
  },

  openModal: (kind, tab) => {
    set((s) => ({ modal: kind, globalSettingsTab: tab ?? s.globalSettingsTab }));
  },

  closeModal: () => set({ modal: null }),

  setAvailableUpdate: (info) => set({ availableUpdate: info }),

  pushToast: (kind, message) => {
    const id = ++toastSeq;
    set((s) => ({ toasts: [...s.toasts.slice(-3), { id, kind, message }] }));
    window.setTimeout(() => get().dismissToast(id), 4200);
  },

  dismissToast: (id) => {
    set((s) => ({ toasts: s.toasts.filter((t) => t.id !== id) }));
  },
}));
