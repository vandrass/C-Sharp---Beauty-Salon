import { translate } from '../../core/i18n/i18n';
import { addDays } from '../calendar/time';

export type ReportGrouping = 'Day' | 'Week' | 'Month';

export interface RevenuePeriod {
  start: string;
  revenue: number;
  invoices: number;
}

export interface RevenueBreakdown {
  name: string;
  count: number;
  revenue: number;
}

export interface RevenueReport {
  salonName: string;
  from: string;
  to: string;
  grouping: ReportGrouping;
  currency: string;
  revenue: number;
  refunded: number;
  invoices: number;
  periods: RevenuePeriod[];
  byService: RevenueBreakdown[];
  byStaff: RevenueBreakdown[];
}

export interface ReportQuery {
  from: string;
  to: string;
  groupBy: ReportGrouping;
}

export type ExportFormat = 'csv' | 'xlsx' | 'pdf';

/** Mirrors Revenue.MaxRangeDays on the server. */
export const MAX_RANGE_DAYS = 400;

export type RangePreset = 'thisMonth' | 'lastMonth' | 'last30' | 'thisYear' | 'custom';

export const PRESET_LABELS: Record<RangePreset, string> = {
  thisMonth: translate('reports.presets.thisMonth'),
  lastMonth: translate('reports.presets.lastMonth'),
  last30: translate('reports.presets.last30'),
  thisYear: translate('reports.presets.thisYear'),
  custom: translate('reports.presets.custom'),
};

/** Date range and a sensible grouping for a preset, relative to `today` ("yyyy-MM-dd"). */
export function presetRange(preset: Exclude<RangePreset, 'custom'>, today: string): ReportQuery {
  const [y, m] = today.split('-').map(Number);
  const monthStart = `${today.slice(0, 7)}-01`;
  switch (preset) {
    case 'thisMonth':
      return { from: monthStart, to: today, groupBy: 'Day' };
    case 'lastMonth': {
      const start = m === 1 ? `${y - 1}-12-01` : `${y}-${String(m - 1).padStart(2, '0')}-01`;
      return { from: start, to: addDays(monthStart, -1), groupBy: 'Day' };
    }
    case 'last30':
      return { from: addDays(today, -29), to: today, groupBy: 'Day' };
    case 'thisYear':
      return { from: `${y}-01-01`, to: today, groupBy: 'Month' };
  }
}

/** Days in an inclusive range, or 0 when it is invalid. */
export function rangeDays(from: string, to: string): number {
  if (!from || !to) {
    return 0;
  }
  const days = (Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000 + 1;
  return Number.isFinite(days) && days > 0 ? days : 0;
}

/** Share of the total as a whole percentage, for the breakdown tables. */
export function share(value: number, total: number): number {
  return total > 0 ? Math.round((value / total) * 100) : 0;
}
