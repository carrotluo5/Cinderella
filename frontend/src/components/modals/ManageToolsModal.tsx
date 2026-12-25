import { useEffect, useState, type PointerEvent as ReactPointerEvent } from 'react';
import { createPortal } from 'react-dom';
import { Eye, EyeOff, GripVertical, Plus, RotateCcw, Trash2 } from 'lucide-react';
import { rpc } from '../../bridge/client';
import type { QuickTool } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { ModalShell } from './ModalShell';

interface DragState {
  id: string;
  name: string;
  x: number;
  y: number;
}

export function ManageToolsModal() {
  const tools = useLauncherStore((s) => s.tools);
  const loadTools = useLauncherStore((s) => s.loadTools);
  const pushToast = useLauncherStore((s) => s.pushToast);
  const closeModal = useLauncherStore((s) => s.closeModal);

  const [name, setName] = useState('');
  const [url, setUrl] = useState('');
  const [drag, setDrag] = useState<DragState | null>(null);
  const [order, setOrder] = useState<QuickTool[]>(tools);

  useEffect(() => {
    setOrder(tools);
  }, [tools]);

  const showError = (err: unknown) =>
    pushToast('error', err instanceof Error ? err.message : String(err));

  const handleAdd = async () => {
    if (!name.trim() || !url.trim()) return;
    try {
      await rpc('tools.add', { name: name.trim(), url: url.trim() });
      setName('');
      setUrl('');
      await loadTools();
      pushToast('success', '已添加快捷工具。');
    } catch (err) {
      showError(err);
    }
  };

  const startDrag = (tool: QuickTool, ev: ReactPointerEvent<HTMLButtonElement>) => {
    ev.preventDefault();
    const clamp = (x: number, y: number) => ({
      x: Math.min(Math.max(x, 128), 1252 - 180),
      y: Math.min(Math.max(y, 24), 716 - 42),
    });
    const init = clamp(ev.clientX + 10, ev.clientY - 16);
    setDrag({ id: tool.id, name: tool.name, ...init });

    let latestOrder = order;
    const onMove = (e: PointerEvent) => {
      const pos = clamp(e.clientX + 10, e.clientY - 16);
      setDrag({ id: tool.id, name: tool.name, ...pos });
      const el = document.elementFromPoint(e.clientX, e.clientY);
      const row = el?.closest('[data-tool-row-id]') as HTMLElement | null;
      const hoverId = row?.dataset.toolRowId;
      if (hoverId && hoverId !== tool.id) {
        setOrder((prev) => {
          const from = prev.findIndex((t) => t.id === tool.id);
          const to = prev.findIndex((t) => t.id === hoverId);
          if (from < 0 || to < 0 || from === to) return prev;
          const copy = [...prev];
          const [moved] = copy.splice(from, 1);
          copy.splice(to, 0, moved);
          latestOrder = copy;
          return copy;
        });
      }
    };

    const onUp = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', onUp);
      setDrag(null);
      void rpc('tools.reorder', { orderedIds: latestOrder.map((t) => t.id) })
        .then(() => loadTools())
        .catch(showError);
    };

    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', onUp);
  };

  return (
    <ModalShell
      title="管理快捷工具栏"
      subtitle="按住左侧手柄拖动排序，支持隐藏内置链接或添加自定义网页快捷方式"
      widthClass="w-[640px]"
      onClose={closeModal}
      footer={
        <div className="flex w-full items-center justify-between">
          <button
            type="button"
            onClick={() => void rpc('tools.reset').then(() => loadTools()).then(() => pushToast('info', '已重置默认快捷工具。')).catch(showError)}
            className="flex items-center gap-1.5 rounded-lg border border-white/12 px-3 py-1.5 text-xs text-zinc-300 hover:bg-white/10"
          >
            <RotateCcw className="h-3.5 w-3.5" />
            <span>恢复默认</span>
          </button>
          <button
            type="button"
            onClick={closeModal}
            className="rounded-lg bg-white/10 px-4 py-1.5 text-xs font-medium text-white hover:bg-white/20"
          >
            完成
          </button>
        </div>
      }
    >
      <div className="flex flex-col gap-4">
        <div className="flex items-center gap-2">
          <input
            type="text"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="名称（如：白银城地图）"
            className="w-40 rounded-xl border border-white/15 bg-black/40 px-3 py-2 text-xs text-white outline-none focus:border-white/35"
          />
          <input
            type="text"
            value={url}
            onChange={(e) => setUrl(e.target.value)}
            onKeyDown={(e) => { if (e.key === 'Enter') void handleAdd(); }}
            placeholder="https://..."
            className="font-mono-tech flex-1 rounded-xl border border-white/15 bg-black/40 px-3 py-2 text-xs text-white outline-none focus:border-white/35"
          />
          <button
            type="button"
            onClick={() => void handleAdd()}
            className="flex items-center gap-1 rounded-xl px-3.5 py-2 text-xs font-semibold"
            style={{ backgroundColor: 'var(--accent)', color: 'var(--accent-fg)' }}
          >
            <Plus className="h-3.5 w-3.5" />
            <span>添加</span>
          </button>
        </div>

        <div className="flex flex-col gap-2">
          {order.map((tool) => (
            <div
              key={tool.id}
              data-tool-row-id={tool.id}
              className={`flex items-center justify-between gap-2 rounded-xl border border-white/10 bg-white/[0.03] px-3 py-2.5 text-xs ${
                drag?.id === tool.id ? 'opacity-40' : ''
              }`}
            >
              <div className="flex min-w-0 flex-1 items-center gap-2.5">
                <button
                  type="button"
                  onPointerDown={(e) => startDrag(tool, e)}
                  className="cursor-grab rounded p-1 text-zinc-400 hover:bg-white/10 hover:text-white active:cursor-grabbing"
                  title="拖动排序"
                >
                  <GripVertical className="h-4 w-4" />
                </button>
                <div className="min-w-0">
                  <div className="flex items-center gap-1.5">
                    <span className="truncate font-medium text-white">{tool.name}</span>
                    {tool.builtIn && (
                      <span className="shrink-0 rounded bg-white/10 px-1.5 py-px text-[10px] text-zinc-300">
                        {tool.serverId === 'cn' ? '国服' : tool.serverId === 'global' ? '国际服' : '全局'}
                      </span>
                    )}
                  </div>
                  <div className="font-mono-tech truncate text-[10px] text-zinc-400">{tool.url}</div>
                </div>
              </div>
              <div className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={() => void rpc('tools.setVisible', { id: tool.id, visible: !tool.visible }).then(() => loadTools()).catch(showError)}
                  className="rounded-lg p-1.5 text-zinc-300 hover:bg-white/10"
                  title={tool.visible ? '隐藏' : '显示'}
                >
                  {tool.visible ? <Eye className="h-3.5 w-3.5" /> : <EyeOff className="h-3.5 w-3.5 text-zinc-500" />}
                </button>
                {!tool.builtIn && (
                  <button
                    type="button"
                    onClick={() => void rpc('tools.delete', { id: tool.id }).then(() => loadTools()).catch(showError)}
                    className="rounded-lg p-1.5 text-zinc-400 hover:bg-red-500/20 hover:text-red-300"
                    title="删除"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                )}
              </div>
            </div>
          ))}
        </div>
      </div>

      {drag && createPortal(
        <div
          data-testid="tools-drag-ghost"
          className="hg-popover pointer-events-none fixed z-[90] w-44 truncate rounded-xl px-3 py-2 text-xs font-medium text-white"
          style={{ left: drag.x, top: drag.y }}
        >
          {drag.name}
        </div>,
        document.body,
      )}
    </ModalShell>
  );
}
