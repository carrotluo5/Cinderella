import { useEffect, useState } from 'react';
import {
  BookOpen,
  Compass,
  ExternalLink,
  FolderOpen,
  Link2,
  Plus,
  Settings2,
  ShoppingBag,
  Wrench,
} from 'lucide-react';
import { rpc } from '../bridge/client';
import type { QuickTool, TemplateSocialItem } from '../bridge/types';
import { useLauncherStore } from '../store/useLauncherStore';
import { FrostLayer } from './StageFrost';

const itemBtnClass =
  'group relative flex h-10 w-10 items-center justify-center rounded-full text-white/95 drop-shadow-[0_1px_4px_rgba(0,0,0,0.4)] transition hover:bg-white/24 hover:text-white';
const tooltipClass =
  'pointer-events-none absolute right-full mr-3 whitespace-nowrap rounded-[10px] bg-[#24252c] px-2.5 py-1 text-xs text-zinc-100 opacity-0 shadow-xl transition-opacity group-hover:opacity-100';

export function QuickToolRail() {
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const server = useLauncherStore((s) => s.servers.find((x) => x.serverId === s.selectedServerId));
  const template = useLauncherStore((s) => s.templates[s.selectedServerId]);
  const tools = useLauncherStore((s) => s.tools);
  const openOfficialLauncher = useLauncherStore((s) => s.openOfficialLauncher);
  const openModal = useLauncherStore((s) => s.openModal);

  const visibleTools = tools.filter(
    (t) => t.visible && (!t.serverId || t.serverId === selectedServerId),
  );
  const socialLinks = (template?.socialLinks ?? [])
    .filter((s) => Boolean(s.url && s.iconUrl))
    .slice(0, 3);

  const compact = visibleTools.length + socialLinks.length >= 6;

  return (
    <aside
      data-testid="quick-tool-rail"
      className={`hg-tool-rail absolute right-0 top-1/2 z-20 flex -translate-y-1/2 flex-col items-center rounded-l-[18px] px-2 ${
        compact ? 'gap-1 py-2.5' : 'gap-1.5 py-3'
      }`}
    >
      <FrostLayer />

      {visibleTools.map((tool) => (
        <button
          key={tool.id}
          type="button"
          data-testid={`quick-tool-item-${tool.id}`}
          onClick={() => void rpc('app.openExternal', { url: tool.url })}
          title={tool.name}
          className={itemBtnClass}
        >
          <ToolRailIcon tool={tool} />
          <span className={tooltipClass}>{tool.name}</span>
        </button>
      ))}

      {socialLinks.map((item) => (
        <button
          key={`${item.name}_${item.url}`}
          type="button"
          onClick={() => void rpc('app.openExternal', { url: item.url })}
          title={item.name}
          className={itemBtnClass}
        >
          <SocialLinkIcon item={item} />
          <span className={tooltipClass}>{item.name}</span>
        </button>
      ))}

      <button
        type="button"
        data-testid="quick-tool-manage-btn"
        onClick={() => openModal('manageTools')}
        title="管理 / 添加快捷工具"
        className={itemBtnClass}
      >
        <span className="flex h-6 w-6 items-center justify-center rounded-full bg-white/16 transition-transform group-hover:scale-110 group-hover:bg-white/26">
          <Plus className="h-3.5 w-3.5 text-white" />
        </span>
        <span className={tooltipClass}>管理 / 添加快捷工具</span>
      </button>

      <div className="my-0.5 h-px w-5 bg-white/35" />

      {server?.gameRootPath && (
        <button
          type="button"
          onClick={() => void rpc('servers.openFolder', { serverId: server.serverId, kind: 'game' })}
          title="打开游戏目录"
          className={itemBtnClass}
        >
          <FolderOpen className="h-[18px] w-[18px]" />
          <span className={tooltipClass}>打开游戏目录</span>
        </button>
      )}

      {server?.hasOfficialLauncher && (
        <button
          type="button"
          onClick={() => void openOfficialLauncher(server.serverId)}
          title="唤起官方启动器"
          className={itemBtnClass}
        >
          <ExternalLink className="h-[18px] w-[18px]" />
          <span className={tooltipClass}>唤起官方启动器</span>
        </button>
      )}

      <button
        type="button"
        onClick={() => openModal('serverSettings')}
        title="区服设置"
        className={itemBtnClass}
      >
        {server?.isInstalled ? (
          <Settings2 className="h-[18px] w-[18px]" />
        ) : (
          <Wrench className="h-[18px] w-[18px] text-amber-300" />
        )}
        <span className={tooltipClass}>区服设置</span>
      </button>
    </aside>
  );
}

function ToolRailIcon({ tool }: { tool: QuickTool }) {
  const [imgErr, setImgErr] = useState(false);

  useEffect(() => {
    setImgErr(false);
  }, [tool.customIconUrl]);

  if (tool.customIconUrl && !imgErr) {
    return (
      <img
        src={tool.customIconUrl}
        alt={tool.name}
        onError={() => setImgErr(true)}
        className="h-5 w-5 rounded-[6px] object-contain transition-transform group-hover:scale-110"
      />
    );
  }

  switch (tool.iconKey) {
    case 'site':
    case 'globe-gold':
    case 'globe-silver':
      return <Compass className="h-[19px] w-[19px] transition-transform group-hover:scale-110" style={{ color: 'var(--accent)' }} />;
    case 'store':
    case 'wallet':
    case 'wallet-silver':
      return <ShoppingBag className="h-[18px] w-[18px] transition-transform group-hover:scale-110" />;
    case 'wiki':
    case 'book':
      return <BookOpen className="h-[18px] w-[18px] transition-transform group-hover:scale-110" />;
    default: {
      const ch = tool.name.trim()[0]?.toUpperCase();
      return ch ? (
        <span className="flex h-5 w-5 items-center justify-center rounded-[6px] bg-gradient-to-br from-sky-400/80 to-teal-400/80 text-[11px] font-bold text-slate-950 transition-transform group-hover:scale-110">
          {ch}
        </span>
      ) : (
        <Link2 className="h-[18px] w-[18px] transition-transform group-hover:scale-110" />
      );
    }
  }
}

function SocialLinkIcon({ item }: { item: TemplateSocialItem }) {
  const [imgErr, setImgErr] = useState(false);

  useEffect(() => {
    setImgErr(false);
  }, [item.iconUrl]);

  if (!imgErr && item.iconUrl) {
    return (
      <img
        src={item.iconUrl}
        alt={item.name}
        onError={() => setImgErr(true)}
        className="h-5 w-5 object-contain transition-transform group-hover:scale-110"
      />
    );
  }
  return <Link2 className="h-[18px] w-[18px] transition-transform group-hover:scale-110" />;
}
