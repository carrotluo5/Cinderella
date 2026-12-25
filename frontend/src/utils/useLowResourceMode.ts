import { useEffect, useState } from 'react';
import { onBridgeEvent } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';

export function useLowResourceMode(): boolean {
  const pref = useLauncherStore((s) => Boolean(s.settings?.lowResourceMode));
  const [activity, setActivity] = useState({ hidden: false, minimized: false, gameRunning: false });

  useEffect(() => {
    return onBridgeEvent((msg) => {
      if (msg.event === 'window.activityChanged' && msg.payload && typeof msg.payload === 'object') {
        const p = msg.payload as { hidden?: boolean; minimized?: boolean; gameRunning?: boolean };
        setActivity({
          hidden: Boolean(p.hidden),
          minimized: Boolean(p.minimized),
          gameRunning: Boolean(p.gameRunning),
        });
      }
    });
  }, []);

  return activity.hidden || activity.minimized || (pref && activity.gameRunning);
}
