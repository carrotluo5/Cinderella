import type { RpcEventMessage } from './types';

interface WebView2Chrome {
  webview?: {
    postMessage: (message: unknown) => void;
    addEventListener: (type: 'message', listener: (ev: MessageEvent) => void) => void;
  };
}

interface RpcResponseEnvelope {
  id: string;
  ok: boolean;
  data?: unknown;
  error?: string;
}

export function isWebView2(): boolean {
  return Boolean((window as unknown as { chrome?: WebView2Chrome }).chrome?.webview);
}

let seq = 0;
const pending = new Map<string, { resolve: (v: unknown) => void; reject: (e: Error) => void; timer: number }>();
const listeners = new Set<(msg: RpcEventMessage) => void>();
let initialized = false;

function ensureListener() {
  if (initialized || !isWebView2()) return;
  initialized = true;
  const webview = (window as unknown as { chrome: WebView2Chrome }).chrome.webview!;
  webview.addEventListener('message', (ev: MessageEvent) => {
    const msg = typeof ev.data === 'string' ? JSON.parse(ev.data) : ev.data;
    if (!msg || typeof msg !== 'object') return;
    if ('id' in msg && typeof msg.id === 'string' && pending.has(msg.id)) {
      const entry = pending.get(msg.id)!;
      pending.delete(msg.id);
      window.clearTimeout(entry.timer);
      const env = msg as RpcResponseEnvelope;
      if (env.ok) entry.resolve(env.data);
      else entry.reject(new Error(env.error || 'RPC 请求失败'));
      return;
    }
    if ('event' in msg && typeof msg.event === 'string') {
      const evt = msg as RpcEventMessage;
      listeners.forEach((fn) => fn(evt));
    }
  });
}

export function onBridgeEvent(handler: (msg: RpcEventMessage) => void): () => void {
  ensureListener();
  listeners.add(handler);
  return () => listeners.delete(handler);
}

export async function rpc<T = unknown>(method: string, params?: Record<string, unknown>, timeoutMs = 30000): Promise<T> {
  if (!isWebView2()) {
    const { handlePreviewRpc } = await import('./preview');
    return (await handlePreviewRpc(method, params)) as T;
  }
  ensureListener();
  const id = `r-${++seq}`;
  return new Promise<T>((resolve, reject) => {
    const timer = window.setTimeout(() => {
      pending.delete(id);
      reject(new Error(`RPC 超时：${method}`));
    }, timeoutMs);
    pending.set(id, {
      resolve: (v) => resolve(v as T),
      reject,
      timer,
    });
    (window as unknown as { chrome: WebView2Chrome }).chrome.webview!.postMessage({
      id,
      method,
      params: params ?? {},
    });
  });
}
