import { useMemo } from 'react';
import { NoticePanel as KitNoticePanel, type NoticeListItem } from '@launcher-kit/ui';
import { rpc } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';

const CATEGORIES = ['全部', '活动', '公告'] as const;

export function NoticePanel({ lowResource = false }: { lowResource?: boolean }) {
  const serverId = useLauncherStore((s) => s.selectedServerId);
  const template = useLauncherStore((s) => s.templates[serverId]);

  const banners = useMemo(
    () => (template?.carousel ?? []).map((b) => ({ imageUrl: b.imageUrl, url: b.link })),
    [template?.carousel],
  );

  const notices = useMemo<NoticeListItem[]>(
    () => [
      ...(template?.activities ?? []).map((item) => ({
        category: '活动',
        title: item.title,
        date: item.date,
        url: item.link,
      })),
      ...(template?.announcements ?? []).map((item) => ({
        category: '公告',
        title: item.title,
        date: item.date,
        url: item.link,
      })),
    ],
    [template?.activities, template?.announcements],
  );

  return (
    <KitNoticePanel
      resetKey={serverId}
      banners={banners}
      notices={notices}
      categories={CATEGORIES}
      lowResource={lowResource}
      panelWidthClass="w-[552px] max-w-[min(552px,calc(100vw-460px))]"
      bannerWidthClass="w-[276px]"
      onOpenExternal={(url) => void rpc('app.openExternal', { url })}
    />
  );
}
