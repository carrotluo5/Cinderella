import { useEffect, useState } from 'react';
import { ExternalLink } from 'lucide-react';
import { rpc } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';
import { FrostLayer } from './StageFrost';

export function NoticePanel({ lowResource }: { lowResource: boolean }) {
  const serverId = useLauncherStore((s) => s.selectedServerId);
  const template = useLauncherStore((s) => s.templates[serverId]);
  const [tab, setTab] = useState<'active' | 'announcement'>('active');
  const [slideIdx, setSlideIdx] = useState(0);

  const carousel = template?.carousel ?? [];
  const items = tab === 'active' ? (template?.activities ?? []) : (template?.announcements ?? []);

  useEffect(() => {
    setSlideIdx(0);
  }, [serverId]);

  useEffect(() => {
    if (lowResource || carousel.length <= 1) return;
    const timer = window.setInterval(() => {
      setSlideIdx((i) => (i + 1) % carousel.length);
    }, 5500);
    return () => window.clearInterval(timer);
  }, [carousel.length, lowResource]);

  const currentSlide = carousel[slideIdx];

  return (
    <div className="hg-notices relative flex w-[348px] flex-col overflow-hidden rounded-[16px] p-3 ring-1 ring-white/10">
      <FrostLayer />

      {currentSlide && (
        <button
          type="button"
          onClick={() => currentSlide.link && void rpc('app.openExternal', { url: currentSlide.link })}
          className="group relative mb-2.5 h-[132px] w-full overflow-hidden rounded-xl bg-black/40"
        >
          <img
            src={currentSlide.imageUrl}
            alt=""
            className="h-full w-full object-cover transition duration-300 group-hover:scale-[1.03]"
          />
          {carousel.length > 1 && (
            <div className="absolute bottom-2 right-2 flex items-center gap-1 rounded-full bg-black/50 px-2 py-1">
              {carousel.map((_, i) => (
                <span
                  key={i}
                  onClick={(e) => {
                    e.stopPropagation();
                    setSlideIdx(i);
                  }}
                  className="h-1.5 cursor-pointer rounded-full transition-all"
                  style={{
                    width: i === slideIdx ? 14 : 6,
                    backgroundColor: i === slideIdx ? 'var(--accent)' : 'rgba(255,255,255,0.4)',
                  }}
                />
              ))}
            </div>
          )}
        </button>
      )}

      <div className="mb-2 flex items-center gap-4 border-b border-white/10 px-1 pb-1.5 text-xs">
        <button
          type="button"
          onClick={() => setTab('active')}
          className={`relative pb-1 font-semibold transition ${tab === 'active' ? 'text-white' : 'text-zinc-400 hover:text-zinc-200'}`}
        >
          <span>活动</span>
          {tab === 'active' && (
            <span className="absolute inset-x-0 -bottom-[7px] h-[2px] rounded-full" style={{ backgroundColor: 'var(--accent)' }} />
          )}
        </button>
        <button
          type="button"
          onClick={() => setTab('announcement')}
          className={`relative pb-1 font-semibold transition ${tab === 'announcement' ? 'text-white' : 'text-zinc-400 hover:text-zinc-200'}`}
        >
          <span>公告</span>
          {tab === 'announcement' && (
            <span className="absolute inset-x-0 -bottom-[7px] h-[2px] rounded-full" style={{ backgroundColor: 'var(--accent)' }} />
          )}
        </button>
      </div>

      <div className="flex max-h-[116px] flex-col gap-1 overflow-y-auto pr-0.5">
        {items.length === 0 ? (
          <div className="py-5 text-center text-xs text-zinc-400">暂无本地公告缓存</div>
        ) : (
          items.slice(0, 5).map((item, idx) => (
            <button
              key={`${item.title}-${idx}`}
              type="button"
              onClick={() => item.link && void rpc('app.openExternal', { url: item.link })}
              className="group flex items-center justify-between gap-2 rounded-lg px-2 py-1.5 text-left text-xs text-zinc-200 transition hover:bg-white/8"
            >
              <span className="truncate group-hover:text-white">{item.title}</span>
              <span className="flex shrink-0 items-center gap-1 text-[10px] text-zinc-400">
                {item.date && <span>{item.date}</span>}
                {item.link && <ExternalLink className="h-3 w-3 opacity-0 transition group-hover:opacity-100" />}
              </span>
            </button>
          ))
        )}
      </div>
    </div>
  );
}
