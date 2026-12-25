import { useEffect, useState } from 'react';
import { useFrostSource } from './StageFrost';
import { useLauncherStore } from '../store/useLauncherStore';

export function HeroBackdrop({ lowResource }: { lowResource: boolean }) {
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const server = useLauncherStore((s) => s.servers.find((x) => x.serverId === s.selectedServerId));
  const template = useLauncherStore((s) => s.templates[s.selectedServerId]);

  const customVideo = server?.customMediaType === 'video' ? server.customMediaUrl : '';
  const customImage = server?.customMediaType === 'image' ? server.customMediaUrl : '';
  const coverUrl = customImage || template?.heroImageUrl || '';
  const [imgFailed, setImgFailed] = useState(false);

  useEffect(() => {
    setImgFailed(false);
  }, [coverUrl]);

  const stageRef = useFrostSource(imgFailed ? '' : coverUrl, customVideo, lowResource);
  const isGlobal = selectedServerId === 'global';

  return (
    <div ref={stageRef} className="pointer-events-none absolute inset-0 z-0 overflow-hidden">
      {/* Victorian obsidian-silver atmospheric fallback */}
      <div
        className="absolute inset-0"
        style={{
          background: isGlobal
            ? 'radial-gradient(circle at 72% 24%, rgba(124, 162, 212, 0.34), transparent 52%), radial-gradient(circle at 18% 82%, rgba(44, 62, 92, 0.45), transparent 56%), linear-gradient(155deg, #101520 0%, #19202e 48%, #0f1218 100%)'
            : 'radial-gradient(circle at 72% 24%, rgba(212, 184, 128, 0.30), transparent 52%), radial-gradient(circle at 18% 82%, rgba(62, 56, 48, 0.48), transparent 56%), linear-gradient(155deg, #141316 0%, #222024 48%, #101116 100%)',
        }}
      />

      {customVideo && !lowResource && (
        <video
          key={customVideo}
          src={customVideo}
          autoPlay
          loop
          muted
          playsInline
          className="h-full w-full object-cover object-center"
        />
      )}

      {!customVideo && coverUrl && !imgFailed && (
        <img
          key={coverUrl}
          src={coverUrl}
          alt=""
          onError={() => setImgFailed(true)}
          className="h-full w-full object-cover object-center transition-opacity duration-300"
        />
      )}

      {/* Subtle watermark emblem when no artwork exists */}
      {(!coverUrl || imgFailed) && !customVideo && (
        <div className="absolute right-14 top-1/2 -translate-y-1/2 opacity-[0.06]">
          <div className="font-mono-tech text-[104px] font-black tracking-[0.20em] text-white">
            {isGlobal ? 'SILVER' : 'CINDERELLA'}
          </div>
        </div>
      )}

      {/* Readability vignette */}
      <div
        className="absolute inset-0"
        style={{
          background:
            'linear-gradient(180deg, rgba(10,12,18,0.52) 0%, rgba(10,12,18,0.08) 38%, rgba(10,12,18,0.68) 100%)',
        }}
      />
    </div>
  );
}
