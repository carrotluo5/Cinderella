import { useEffect, useState } from 'react';
import { rpc } from '../../bridge/client';
import type { PlaytimeStats } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { formatDuration, sumPlaytimeHours } from '../../utils/format';
import { ModalShell } from './ModalShell';

export function PlaytimeModal() {
  const server = useLauncherStore((s) => s.servers.find((x) => x.serverId === s.selectedServerId));
  const closeModal = useLauncherStore((s) => s.closeModal);
  const [range, setRange] = useState<7 | 30>(7);
  const [stats, setStats] = useState<PlaytimeStats | null>(null);

  useEffect(() => {
    if (!server) return;
    let active = true;
    void rpc<PlaytimeStats>('playtime.getStats', { serverId: server.serverId, rangeDays: range })
      .then((res) => { if (active) setStats(res); })
      .catch(() => {});
    return () => { active = false; };
  }, [server, range]);

  if (!server) return null;

  const maxSec = Math.max(60, ...(stats?.days.map((d) => d.seconds) ?? [60]));

  return (
    <ModalShell
      title={`游玩时长统计 — ${server.displayName}`}
      subtitle="本地按自然日记录，通过本启动器直启时自动累计"
      widthClass="w-[660px]"
      onClose={closeModal}
    >
      <div className="flex flex-col gap-4">
        <div className="grid grid-cols-4 gap-3">
          {[
            ['今日', stats?.todaySeconds ?? 0],
            ['本周', stats?.weekSeconds ?? 0],
            ['本月', stats?.monthSeconds ?? 0],
            ['累计', stats?.totalSeconds ?? 0],
          ].map(([label, sec]) => (
            <div key={String(label)} className="rounded-xl border border-white/10 bg-white/[0.03] px-3.5 py-3">
              <div className="text-[11px] text-zinc-400">{label}</div>
              <div className="font-mono-tech mt-1 text-lg font-bold text-white">
                {sumPlaytimeHours(Number(sec))}h
              </div>
              <div className="text-[10px] text-zinc-500">{formatDuration(Number(sec))}</div>
            </div>
          ))}
        </div>

        <div className="rounded-2xl border border-white/10 bg-black/25 p-4">
          <div className="mb-3 flex items-center justify-between">
            <span className="text-xs font-semibold text-zinc-200">每日游玩时长趋势</span>
            <div className="flex gap-1 rounded-lg bg-black/40 p-0.5 text-[11px]">
              {([7, 30] as const).map((r) => (
                <button
                  key={r}
                  type="button"
                  onClick={() => setRange(r)}
                  className={`rounded-md px-2.5 py-1 transition ${range === r ? 'font-bold' : 'text-zinc-400 hover:text-white'}`}
                  style={range === r ? { backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' } : undefined}
                >
                  近 {r} 天
                </button>
              ))}
            </div>
          </div>

          <div className="flex h-40 items-end gap-1.5 px-1">
            {(stats?.days ?? []).map((pt) => {
              const pct = pt.seconds > 0 ? Math.max(6, (pt.seconds / maxSec) * 100) : 2;
              return (
                <div
                  key={pt.date}
                  title={`${pt.date}: ${formatDuration(pt.seconds)}`}
                  className="group flex h-full flex-1 flex-col items-center justify-end gap-1"
                >
                  <div
                    className="w-full rounded-t-md transition-all"
                    style={{
                      height: `${pct}%`,
                      backgroundColor: pt.seconds > 0 ? 'var(--accent)' : 'rgba(255,255,255,0.08)',
                      opacity: pt.seconds > 0 ? 0.9 : 1,
                    }}
                  />
                  {range === 7 && (
                    <span className="font-mono-tech text-[9px] text-zinc-500">
                      {pt.date.slice(5)}
                    </span>
                  )}
                </div>
              );
            })}
          </div>
        </div>
      </div>
    </ModalShell>
  );
}
