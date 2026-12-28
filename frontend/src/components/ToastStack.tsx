import { ToastStack as KitToastStack } from '@launcher-kit/ui';
import { useLauncherStore } from '../store/useLauncherStore';

export function ToastStack() {
  const toasts = useLauncherStore((s) => s.toasts);
  const dismiss = useLauncherStore((s) => s.dismissToast);

  return (
    <KitToastStack
      toasts={toasts.map((t) => ({ ...t, id: String(t.id) }))}
      onDismiss={(id) => dismiss(Number(id))}
      className="pointer-events-none fixed right-6 top-16 z-[60] flex w-[340px] flex-col gap-2"
    />
  );
}
