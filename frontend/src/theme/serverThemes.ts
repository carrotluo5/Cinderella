export interface ThemeTokens {
  accent: string;
  accentHover: string;
  accentPressed: string;
  accentFg: string;
  accentGlow: string;
  badgeText: string;
}

const AZURE_THEME: ThemeTokens = {
  accent: '#84BDF7',
  accentHover: '#9DCEFA',
  accentPressed: '#67A3E0',
  accentFg: '#0B1524',
  accentGlow: 'rgba(132, 189, 247, 0.34)',
  badgeText: '#B8D9FC',
};

const CHAMPAGNE_THEME: ThemeTokens = {
  accent: '#E8D5A3',
  accentHover: '#F2E4BD',
  accentPressed: '#CFB982',
  accentFg: '#14120C',
  accentGlow: 'rgba(232, 213, 163, 0.34)',
  badgeText: '#F2E4BD',
};

const SAKURA_THEME: ThemeTokens = {
  accent: '#FB7299',
  accentHover: '#FF88AA',
  accentPressed: '#E35B82',
  accentFg: '#16090D',
  accentGlow: 'rgba(251, 114, 153, 0.34)',
  badgeText: '#FFD0DE',
};

export function resolveThemeTokens(
  accentMode: 'server' | 'azure' | 'champagne' | undefined,
  serverId: string | undefined,
): ThemeTokens {
  if (accentMode === 'azure') return AZURE_THEME;
  if (accentMode === 'champagne') return CHAMPAGNE_THEME;
  if (serverId === 'global') return CHAMPAGNE_THEME;
  if (serverId === 'bilibili') return SAKURA_THEME;
  return AZURE_THEME;
}

export function applyThemeCssVars(tokens: ThemeTokens): void {
  const root = document.documentElement;
  root.style.setProperty('--accent', tokens.accent);
  root.style.setProperty('--accent-hover', tokens.accentHover);
  root.style.setProperty('--accent-pressed', tokens.accentPressed);
  root.style.setProperty('--accent-fg', tokens.accentFg);
  root.style.setProperty('--accent-glow', tokens.accentGlow);
}
