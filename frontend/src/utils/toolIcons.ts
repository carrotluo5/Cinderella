import silverPalaceIcon from '../assets/silverpalace-icon.png';
import spwikiIcon from '../assets/tools/spwiki.png';
import guciaMapIcon from '../assets/tools/gucia-map.png';
import tooltipMapIcon from '../assets/tools/tooltip-map.png';
import prydwenIcon from '../assets/tools/prydwen.png';

export function matchesServerScope(toolServerId: string | undefined, activeServerId: string): boolean {
  if (!toolServerId || !toolServerId.trim() || !activeServerId || !activeServerId.trim()) {
    return true;
  }
  const target = activeServerId.trim().toLowerCase();
  return toolServerId
    .split(',')
    .some((part) => part.trim().toLowerCase() === target);
}

export function getBuiltInToolIconUrl(iconKey?: string): string {
  switch ((iconKey || '').toLowerCase()) {
    case 'official-site':
    case 'site':
    case 'globe-gold':
    case 'globe-silver':
      return silverPalaceIcon;
    case 'spwiki':
    case 'wiki':
    case 'book':
      return spwikiIcon;
    case 'gucia-map':
      return guciaMapIcon;
    case 'tooltip-map':
      return tooltipMapIcon;
    case 'prydwen':
      return prydwenIcon;
    default:
      return '';
  }
}
