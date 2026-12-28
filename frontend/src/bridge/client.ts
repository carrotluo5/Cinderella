import { createBridgeClient } from '@launcher-kit/ui';
import type { RpcEventMessage } from './types';

const client = createBridgeClient({
  defaultTimeoutMs: 30_000,
  fallbackErrorMessage: 'RPC 请求失败',
  formatTimeoutMessage: (method) => `RPC 超时：${method}`,
  loadPreview: async () => (await import('./preview')).handlePreviewRpc,
});

export function isWebView2(): boolean {
  return client.isWebView2();
}

export function onBridgeEvent(handler: (msg: RpcEventMessage) => void): () => void {
  return client.subscribe(handler);
}

export function rpc<T = unknown>(
  method: string,
  params?: Record<string, unknown>,
  timeoutMs = 30_000,
): Promise<T> {
  return client.rpc<T>(method, params, timeoutMs);
}
