import { useTheme } from './useTheme';

export interface ChartColors {
  /** Main bars and lines. */
  primary: string;
  /** Axis labels and value labels. */
  text: string;
  /** Faint grid lines. */
  grid: string;
  /** Bars that need attention, for example a question that took too long. */
  warning: string;
}

const light: ChartColors = { primary: '#4F46E5', text: '#475569', grid: '#D5DBEA', warning: '#C2570C' };
const dark: ChartColors = { primary: '#A5B4FC', text: '#A9B4CC', grid: '#2A3556', warning: '#FDBA74' };

/** Recharts draws with SVG attributes, which cannot read CSS variables reliably, so charts take plain colours from here. */
export function useChartColors(): ChartColors {
  const { resolved } = useTheme();
  return resolved === 'dark' ? dark : light;
}
