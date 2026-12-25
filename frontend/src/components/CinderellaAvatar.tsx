import avatarUrl from '../assets/cinderella-avatar.png';

export function CinderellaAvatar({ className = 'h-12 w-12' }: { className?: string }) {
  return (
    <img
      src={avatarUrl}
      alt="Cinderella · 厄什栗"
      draggable={false}
      className={`rounded-full object-cover shadow-[0_4px_14px_rgba(0,0,0,0.45)] ${className}`}
    />
  );
}

export function ServerBadgeIcon({ serverId, active }: { serverId: 'cn' | 'global'; active: boolean }) {
  const isGlobal = serverId === 'global';
  const stroke = isGlobal ? '#E8D5A3' : '#84BDF7';
  const bg = isGlobal
    ? active ? 'linear-gradient(145deg, #3A3224 0%, #1B1813 100%)' : 'linear-gradient(145deg, #25221E 0%, #141315 100%)'
    : active ? 'linear-gradient(145deg, #243854 0%, #131B28 100%)' : 'linear-gradient(145deg, #1B2432 0%, #12151D 100%)';

  return (
    <div
      className="relative flex h-12 w-12 items-center justify-center rounded-[13px] border transition"
      style={{
        background: bg,
        borderColor: active ? stroke : 'rgba(255,255,255,0.16)',
        boxShadow: active ? `0 0 18px ${isGlobal ? 'rgba(232,213,163,0.25)' : 'rgba(132,189,247,0.28)'}` : 'none',
      }}
    >
      <svg viewBox="0 0 36 36" className="h-8 w-8" fill="none" aria-hidden="true">
        <circle cx="18" cy="18" r="12.5" stroke={stroke} strokeOpacity={active ? 0.92 : 0.55} strokeWidth="1.4" />
        <polygon points="18,7 22,18 18,29 14,18" fill={stroke} fillOpacity={active ? 0.92 : 0.55} />
        <circle cx="18" cy="18" r="2.4" fill="#14161D" />
      </svg>
      <span
        className="font-mono-tech absolute -bottom-1 -right-1 rounded-md px-1 py-px text-[9px] font-bold leading-tight shadow"
        style={{
          backgroundColor: stroke,
          color: isGlobal ? '#14120C' : '#0B1524',
        }}
      >
        {isGlobal ? 'GL' : 'CN'}
      </span>
    </div>
  );
}
