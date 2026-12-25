import { BookOpen, Globe, Link2, Settings2, Wallet } from 'lucide-react';
import { rpc } from '../bridge/client';
import { useLauncherStore } from '../store/useLauncherStore';
import { FrostLayer } from './StageFrost';

function ToolIcon({ iconKey }: { iconKey: string }) {
  switch (iconKey) {
    case 'globe-gold': return <Globe className="h-4 w-4 text-[#E8D5A3]" />;
    case 'globe-silver': return <Globe className="h-4 w-4 text-[#B8D4F4]" />;
    case 'wallet': return <Wallet className="h-4 w-4 text-[#E8D5A3]" />;
    case 'wallet-silver': return <Wallet className="h-4 w-4 text-[#B8D4F4]" />;
    case 'book': return <BookOpen className="h-4 w-4 text-zinc-200" />;
    default: return <Link2 className="h-4 w-4 text-zinc-200" />;
  }
}

export function QuickToolRail() {
  const tools = useLauncherStore((s) => s.tools);
  const openModal = useLauncherStore((s) => s.openModal);
  const visibleTools = tools.filter((t) => t.visible);

  return (
    <div
      data-testid="quick-tool-rail"
      className="hg-tool-rail absolute right-5 top-1/2 z-20 flex -translate-y-1/2 flex-col items-center gap-2 rounded-2xl p-2"
    >
      <FrostLayer />
      {visibleTools.map((tool) => (
        <button
          key={tool.id}
          type="button"
          data-testid={`quick-tool-item-${tool.id}`}
          onClick={() => void rpc('app.openExternal', { url: tool.url })}
          title={`${tool.name} (${tool.url})`}
          className="flex h-10 w-10 items-center justify-center rounded-xl bg-black/25 transition hover:bg-white/15"
        >
          <ToolIcon iconKey={tool.iconKey} />
        </button>
      ))}
      <div className="my-0.5 h-px w-6 bg-white/15" />
      <button
        type="button"
        data-testid="quick-tool-manage-btn"
        onClick={() => openModal('manageTools')}
        title="管理快捷工具"
        className="flex h-9 w-9 items-center justify-center rounded-xl text-zinc-300 transition hover:bg-white/15 hover:text-white"
      >
        <Settings2 className="h-4 w-4" />
      </button>
    </div>
  );
}
