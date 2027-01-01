import { useEffect, useRef, useState } from 'react';
import { AnimatePresence, motion } from 'framer-motion';
import { useFrostSource } from '@launcher-kit/ui';
import { useLauncherStore } from '../store/useLauncherStore';

export function HeroBackdrop({ lowResource }: { lowResource: boolean }) {
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const server = useLauncherStore((s) => s.servers.find((x) => x.serverId === s.selectedServerId));
  const template = useLauncherStore((s) => s.templates[s.selectedServerId]);
  const covered = useLauncherStore((s) => Boolean(s.modal));

  const customVideo = server?.customMediaType === 'video' ? server.customMediaUrl : '';
  const customImage = server?.customMediaType === 'image' ? server.customMediaUrl : '';
  const coverUrl = customImage || template?.heroImageUrl || '';
  const videoUrl = !lowResource && customVideo ? customVideo : '';

  const [imgFailed, setImgFailed] = useState(false);
  const videoRef = useRef<HTMLVideoElement>(null);

  useEffect(() => {
    setImgFailed(false);
  }, [coverUrl]);

  useEffect(() => {
    const el = videoRef.current;
    if (!el) return;
    if (covered) el.pause();
    else void el.play().catch(() => {});
  }, [videoUrl, covered]);

  const stageRef = useFrostSource(imgFailed ? '' : coverUrl, videoUrl, lowResource);
  const isGlobal = selectedServerId === 'global';
  const isBili = selectedServerId === 'bilibili';
  const showFallback = (!coverUrl || imgFailed) && !videoUrl;

  return (
    <div ref={stageRef} className="pointer-events-none absolute inset-0 z-0 overflow-hidden bg-[#1C1D22]">
      {showFallback && (
        <div
          className="absolute inset-0"
          style={{
            background: isGlobal
              ? 'radial-gradient(circle at 72% 24%, rgba(124, 162, 212, 0.34), transparent 52%), radial-gradient(circle at 18% 82%, rgba(44, 62, 92, 0.45), transparent 56%), linear-gradient(155deg, #101520 0%, #19202e 48%, #0f1218 100%)'
              : isBili
                ? 'radial-gradient(circle at 72% 24%, rgba(251, 114, 153, 0.28), transparent 52%), radial-gradient(circle at 18% 82%, rgba(84, 38, 56, 0.46), transparent 56%), linear-gradient(155deg, #181116 0%, #24171f 48%, #120e12 100%)'
                : 'radial-gradient(circle at 72% 24%, rgba(212, 184, 128, 0.30), transparent 52%), radial-gradient(circle at 18% 82%, rgba(62, 56, 48, 0.48), transparent 56%), linear-gradient(155deg, #141316 0%, #222024 48%, #101116 100%)',
          }}
        >
          <div className="absolute inset-0 flex items-center justify-center px-12 opacity-[0.05]">
            <div className="whitespace-nowrap font-mono-tech text-[84px] font-medium tracking-[0.22em] text-white">
              {isGlobal ? 'SILVER PALACE' : isBili ? 'BILIBILI' : 'CINDERELLA'}
            </div>
          </div>
        </div>
      )}

      <AnimatePresence mode="sync">
        {!videoUrl && coverUrl && !imgFailed && (
          <motion.img
            key={coverUrl}
            src={coverUrl}
            alt=""
            initial={{ opacity: 0, scale: 1.015 }}
            animate={{ opacity: 1, scale: 1 }}
            exit={{ opacity: 0 }}
            transition={{ duration: 0.45, ease: 'easeOut' }}
            onError={() => setImgFailed(true)}
            className="absolute inset-0 h-full w-full object-cover object-center"
          />
        )}
      </AnimatePresence>

      {videoUrl && (
        <video
          ref={videoRef}
          key={videoUrl}
          src={videoUrl}
          loop
          muted
          playsInline
          className="absolute inset-0 h-full w-full object-cover object-center"
        />
      )}

      {/* Minimal top/bottom edge scrims only so cover artwork remains bright */}
      <div className="absolute inset-x-0 top-0 h-20 bg-gradient-to-b from-[#18171a]/38 to-transparent" />
      <div className="absolute inset-x-0 bottom-0 h-24 bg-gradient-to-t from-[#18171a]/36 to-transparent" />
    </div>
  );
}
