import { useCallback, useMemo } from 'react';
import {
  ManageToolsModalContent,
  type ManagedToolItem,
} from '@launcher-kit/ui';
import { isWebView2, rpc } from '../../bridge/client';
import type { ImportedToolIconResult, QuickTool, WebsiteIconProbeResult } from '../../bridge/types';
import { useLauncherStore } from '../../store/useLauncherStore';
import { getBuiltInToolIconUrl, matchesServerScope } from '../../utils/toolIcons';
import { ModalShell } from './ModalShell';

function toManagedTool(tool: QuickTool): ManagedToolItem {
  return {
    id: tool.id,
    name: tool.name,
    url: tool.url,
    iconUrl: tool.customIconUrl || getBuiltInToolIconUrl(tool.iconKey) || '',
    builtIn: tool.builtIn,
    isEnabled: tool.visible,
  };
}

export function ManageToolsModal() {
  const servers = useLauncherStore((s) => s.servers);
  const selectedServerId = useLauncherStore((s) => s.selectedServerId);
  const tools = useLauncherStore((s) => s.tools);
  const loadTools = useLauncherStore((s) => s.loadTools);
  const pushToast = useLauncherStore((s) => s.pushToast);
  const closeModal = useLauncherStore((s) => s.closeModal);

  const activeServer = servers.find((s) => s.serverId === selectedServerId);

  const inScope = useCallback(
    (t: QuickTool) => matchesServerScope(t.serverId, selectedServerId),
    [selectedServerId],
  );

  const activeTools = useMemo(
    () => tools.filter((t) => t.visible && inScope(t)).map(toManagedTool),
    [tools, inScope],
  );
  const builtInTools = useMemo(
    () => tools.filter((t) => t.builtIn && inScope(t)).map(toManagedTool),
    [tools, inScope],
  );
  const customTools = useMemo(
    () => tools.filter((t) => !t.builtIn && inScope(t)).map(toManagedTool),
    [tools, inScope],
  );

  const showError = useCallback(
    (err: unknown) => pushToast('error', err instanceof Error ? err.message : String(err)),
    [pushToast],
  );

  return (
    <ModalShell
      title="管理与排序快捷工具"
      subtitle="左侧可拖拽排序或拖出移除，右侧可添加快捷网站"
      widthClass="w-[840px]"
      onClose={closeModal}
    >
      <ManageToolsModalContent
        nativeHost={isWebView2()}
        scopeLabel={activeServer ? `当前区服：${activeServer.displayName}` : undefined}
        urlPlaceholder="网址，如 https://gucia-library.pages.dev/"
        activeTools={activeTools}
        builtInTools={builtInTools}
        customTools={customTools}
        onReset={async () => {
          try {
            await rpc('tools.reset', { serverId: selectedServerId });
            await loadTools();
            pushToast('info', '已恢复当前区服默认工具与顺位。');
          } catch (err) {
            showError(err);
          }
        }}
        onAddBuiltIn={async (toolId, insertIndex) => {
          try {
            await rpc('tools.setVisible', {
              id: toolId,
              visible: true,
              serverId: selectedServerId,
              ...(insertIndex !== undefined ? { insertIndex } : {}),
            });
            await loadTools();
          } catch (err) {
            showError(err);
          }
        }}
        onAddCustom={async (payload) => {
          await rpc('tools.add', {
            name: payload.name,
            url: payload.url,
            serverId: selectedServerId,
            ...(payload.localIconPath ? { localIconPath: payload.localIconPath } : {}),
            ...(!payload.localIconPath && payload.preFetchedIconPath
              ? { preFetchedIconPath: payload.preFetchedIconPath }
              : {}),
          });
          await loadTools();
          pushToast('success', '已添加自定义快捷工具。');
        }}
        onRemoveTool={async (tool) => {
          try {
            if (tool.builtIn) {
              await rpc('tools.setVisible', { id: tool.id, visible: false });
            } else {
              await rpc('tools.delete', { id: tool.id });
            }
            await loadTools();
          } catch (err) {
            showError(err);
          }
        }}
        onReorderTools={async (orderedIds) => {
          try {
            await rpc('tools.reorder', { orderedIds });
            await loadTools();
          } catch (err) {
            showError(err);
          }
        }}
        onProbeWebsite={(url) => rpc<WebsiteIconProbeResult>('tools.probeWebsite', { url })}
        onPickLocalIcon={() => rpc<ImportedToolIconResult | null>('tools.pickAndImportIcon')}
        onRefreshCustomIcon={async (toolId) => {
          try {
            await rpc('tools.refreshIcon', { id: toolId });
            await loadTools();
            pushToast('info', '已完成图标重新识别。');
          } catch (err) {
            showError(err);
          }
        }}
        onNotify={(kind, msg) => pushToast(kind === 'warn' ? 'error' : kind, msg)}
      />
    </ModalShell>
  );
}
