export function formatChannelName(channel: string): string {
  switch ((channel || '').toLowerCase()) {
    case 'mobile': return '官服手机';
    case 'bilibili': return 'B站账号';
    case 'email': return '邮箱账号';
    case 'google': return 'Google';
    case 'apple': return 'Apple';
    default: return channel || '未知渠道';
  }
}

export function formatDuration(seconds: number): string {
  if (!Number.isFinite(seconds) || seconds <= 0) return '0 分钟';
  const hours = seconds / 3600;
  if (hours >= 1) return `${hours.toFixed(1)} 小时`;
  return `${Math.max(1, Math.round(seconds / 60))} 分钟`;
}

export function formatUnixSeconds(sec: number): string {
  if (!sec || sec <= 0) return '未知';
  const d = new Date(sec * 1000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

export function formatUnixMsDate(ms: number): string {
  if (!ms || ms <= 0) return '未知';
  const d = new Date(ms);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function formatShortHash(hash: string): string {
  if (!hash) return '';
  return hash.slice(0, 8);
}

export function sumPlaytimeHours(seconds: number): string {
  return (Math.max(0, seconds) / 3600).toFixed(1);
}

export function formatBytes(bytes: number): string {
  if (!Number.isFinite(bytes) || bytes <= 0) return '0 B';
  const units = ['B', 'KB', 'MB', 'GB'];
  let val = bytes;
  let idx = 0;
  while (val >= 1024 && idx < units.length - 1) {
    val /= 1024;
    idx++;
  }
  return idx === 0 ? `${Math.round(val)} ${units[idx]}` : `${val.toFixed(1)} ${units[idx]}`;
}
