import { useLowResourceMode as useKitLowResourceMode, type WindowActivityState } from '@launcher-kit/ui';
import { onBridgeEvent } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';

function subscribeWindowActivity(listener: (state: WindowActivityState) => void): () => void {
  return onBridgeEvent((msg) => {
    if (msg.event === 'window.activityChanged' && msg.payload && typeof msg.payload === 'object') {
      const p = msg.payload as { hidden?: boolean; minimized?: boolean; gameRunning?: boolean };
      listener({
        hidden: Boolean(p.hidden),
        minimized: Boolean(p.minimized),
        gameRunning: Boolean(p.gameRunning),
      });
    }
  });
}

export function useLowResourceMode(): boolean {
  const pref = useLauncherStore((s) => Boolean(s.settings?.lowResourceMode));
  return useKitLowResourceMode({
    enabled: pref,
    subscribeActivity: subscribeWindowActivity,
  });
}
