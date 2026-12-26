import silverPalaceIcon from '../assets/silverpalace-icon.png';
import bwikiIcon from '../assets/tools/bwiki.png';
import spwikiIcon from '../assets/tools/spwiki.png';
import tooltipMapIcon from '../assets/tools/tooltip-map.png';
import prydwenIcon from '../assets/tools/prydwen.png';

export function getBuiltInToolIconUrl(iconKey?: string): string {
  switch ((iconKey || '').toLowerCase()) {
    case 'official-site':
    case 'site':
    case 'globe-gold':
    case 'globe-silver':
      return silverPalaceIcon;
    case 'bwiki':
    case 'wiki':
    case 'book':
      return bwikiIcon;
    case 'spwiki':
      return spwikiIcon;
    case 'tooltip-map':
      return tooltipMapIcon;
    case 'prydwen':
      return prydwenIcon;
    default:
      return '';
  }
}
