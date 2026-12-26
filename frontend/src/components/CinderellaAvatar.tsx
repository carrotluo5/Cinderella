import avatarUrl from '../assets/cinderella-avatar.png';
import silverPalaceIcon from '../assets/silverpalace-icon.png';

export function CinderellaAvatar({ className = 'h-[64px] w-[64px]' }: { className?: string }) {
  return (
    <img
      src={avatarUrl}
      alt="Cinderella · 厄什栗"
      draggable={false}
      className={`rounded-[22%] object-cover shadow-[0_4px_14px_rgba(0,0,0,0.45)] ${className}`}
    />
  );
}

export function ServerGameIcon({ alt }: { alt: string }) {
  return (
    <img
      src={silverPalaceIcon}
      alt={alt}
      draggable={false}
      className="h-[50px] w-[50px] select-none rounded-[11px] object-contain transition-transform duration-200 group-hover:scale-105"
    />
  );
}
