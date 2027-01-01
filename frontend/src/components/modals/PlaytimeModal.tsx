import { useEffect, useState } from 'react';
import { rpc } from '../../bridge/client';
import type { PlaytimeStats } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { ModalShell, formatDuration } from '@launcher-kit/ui';

const choiceClass =
  'rounded-lg px-3 py-1.5 text-xs font-medium text-zinc-300 hover:text-white aria-pressed:bg-white/12 aria-pressed:text-[var(--accent)]';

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

  const days = stats?.days ?? [];
  const activeDays = days.filter((d) => d.seconds > 0).length;
  const rangeTotal = days.reduce((sum, d) => sum + d.seconds, 0);

  return (
    <ModalShell
      title={`游玩时长统计 — ${server.displayName}`}
      subtitle="按自然日自动统计本地游玩时长"
      widthClass="w-[700px]"
      onClose={closeModal}
    >
      <div className="flex flex-col gap-4">
        <dl className="grid grid-cols-4 divide-x divide-white/10 rounded-xl bg-white/[0.045] py-4">
          {([
            ['今日', stats?.todaySeconds ?? 0],
            ['本周', stats?.weekSeconds ?? 0],
            ['本月', stats?.monthSeconds ?? 0],
            ['累计', stats?.totalSeconds ?? 0],
          ] as const).map(([label, sec]) => (
            <div key={label} className="px-4">
              <dt className="text-xs text-zinc-400">{label}</dt>
              <dd className="mt-1.5 text-lg font-medium tabular-nums text-white">
                {formatDuration(sec)}
              </dd>
            </div>
          ))}
        </dl>

        <div className="rounded-xl bg-white/[0.03] p-4">
          <div className="flex items-center justify-between gap-3">
            <div>
              <h3 className="text-sm font-semibold text-white">每日游玩时长趋势</h3>
              <p className="mt-1 text-xs text-zinc-400">
                {activeDays > 0
                  ? `游玩 ${activeDays} 天 · 共 ${formatDuration(rangeTotal)}`
                  : `近 ${range} 天暂无游玩记录`}
              </p>
            </div>
            <div className="flex shrink-0 gap-1 rounded-xl bg-black/20 p-1" role="group" aria-label="选择时间范围">
              {([7, 30] as const).map((r) => (
                <button
                  key={r}
                  type="button"
                  aria-pressed={range === r}
                  onClick={() => setRange(r)}
                  className={choiceClass}
                >
                  近 {r} 天
                </button>
              ))}
            </div>
          </div>

          {days.length > 0 ? (
            <DailyChart key={`${server.serverId}_${range}`} days={days} />
          ) : (
            <div className="flex h-40 items-center justify-center text-xs text-zinc-400">
              {stats ? `近 ${range} 天暂无游玩记录` : '正在读取本地记录…'}
            </div>
          )}
        </div>
      </div>
    </ModalShell>
  );
}

function DailyChart({ days }: { days: PlaytimeStats['days'] }) {
  const [selected, setSelected] = useState('');
  const current = days.find((d) => d.date === selected) ?? days.at(-1)!;
  const peak = Math.max(0, ...days.map((d) => d.seconds));
  const unit = peak > 3600 ? 3600 : 60;
  const step = Math.max(1, Math.ceil(peak / (2 * unit)));
  const upper = 2 * step * unit;

  return (
    <div className="mt-4">
      <div className="mb-4 text-right text-xs tabular-nums text-zinc-300" aria-live="polite">
        {current.date}{' '}
        <span className="ml-2 font-semibold text-[var(--accent)]">
          {formatDuration(current.seconds)}
        </span>
      </div>
      <div className="relative mb-6 ml-14 h-36">
        {[0, 1, 2].map((index) => (
          <div
            key={index}
            className="pointer-events-none absolute w-full border-t border-white/10"
            style={{ bottom: `${index * 50}%` }}
          >
            <span className="absolute right-full -translate-y-1/2 whitespace-nowrap pr-2 text-[11px] text-zinc-400">
              {index * step}
              {index > 0 ? (unit === 3600 ? ' 小时' : ' 分钟') : ''}
            </span>
          </div>
        ))}
        <div className="absolute inset-0 flex">
          {days.map(({ date, seconds }, i) => (
            <button
              key={date}
              type="button"
              aria-label={`${date}，${formatDuration(seconds)}`}
              aria-pressed={date === current.date}
              onPointerEnter={() => setSelected(date)}
              onFocus={() => setSelected(date)}
              onClick={() => setSelected(date)}
              className="relative flex min-w-0 flex-1 items-end justify-center rounded-t-sm hover:bg-white/5 focus-visible:outline-[var(--accent)]"
            >
              {seconds > 0 && (
                <span
                  className="w-[64%] max-w-9 rounded-t-[3px] bg-[var(--accent)] transition-opacity"
                  style={{
                    height: `${(seconds / upper) * 100}%`,
                    minHeight: 2,
                    opacity: date === current.date ? 1 : 0.58,
                  }}
                />
              )}
              {(days.length === 7 || i % 5 === 0 || i === days.length - 1) && (
                <span className="absolute top-full mt-2 whitespace-nowrap text-[11px] tabular-nums text-zinc-400">
                  {i === days.length - 1 ? '今天' : date.slice(5).replace('-', '/')}
                </span>
              )}
            </button>
          ))}
        </div>
      </div>
    </div>
  );
}
