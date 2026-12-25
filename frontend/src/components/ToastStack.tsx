import { AnimatePresence, motion } from 'framer-motion';
import { AlertCircle, CheckCircle2, Info, X } from 'lucide-react';
import { useLauncherStore } from '../store/useLauncherStore';

export function ToastStack() {
  const toasts = useLauncherStore((s) => s.toasts);
  const dismiss = useLauncherStore((s) => s.dismissToast);

  return (
    <div className="pointer-events-none fixed right-6 top-16 z-[60] flex w-[340px] flex-col gap-2">
      <AnimatePresence>
        {toasts.map((t) => {
          const Icon = t.kind === 'error' ? AlertCircle : t.kind === 'success' ? CheckCircle2 : Info;
          const color =
            t.kind === 'error'
              ? 'text-red-300 border-red-400/30'
              : t.kind === 'success'
                ? 'text-emerald-300 border-emerald-400/30'
                : 'text-sky-200 border-white/15';

          return (
            <motion.div
              key={t.id}
              data-testid="toast-item"
              initial={{ opacity: 0, x: 18 }}
              animate={{ opacity: 1, x: 0 }}
              exit={{ opacity: 0, x: 18 }}
              transition={{ duration: 0.16 }}
              className={`pointer-events-auto flex items-start gap-2.5 rounded-xl border bg-[#161820]/95 px-3.5 py-2.5 text-xs shadow-2xl ${color}`}
            >
              <Icon className="mt-0.5 h-4 w-4 shrink-0" />
              <span className="min-w-0 flex-1 leading-relaxed text-zinc-100">{t.message}</span>
              <button
                type="button"
                onClick={() => dismiss(t.id)}
                className="rounded p-0.5 text-zinc-400 hover:bg-white/10 hover:text-white"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </motion.div>
          );
        })}
      </AnimatePresence>
    </div>
  );
}
