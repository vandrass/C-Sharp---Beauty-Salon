import { presetRange, rangeDays, share } from './reports.models';

describe('report presets', () => {
  it('computes month, last month (across a year boundary), 30 days and year ranges', () => {
    expect(presetRange('thisMonth', '2026-12-15')).toEqual({
      from: '2026-12-01',
      to: '2026-12-15',
      groupBy: 'Day',
    });
    expect(presetRange('lastMonth', '2026-01-10')).toEqual({
      from: '2025-12-01',
      to: '2025-12-31',
      groupBy: 'Day',
    });
    expect(presetRange('lastMonth', '2026-03-05')).toEqual({
      from: '2026-02-01',
      to: '2026-02-28',
      groupBy: 'Day',
    });
    expect(presetRange('last30', '2026-12-30').from).toBe('2026-12-01');
    expect(presetRange('thisYear', '2026-12-30')).toEqual({
      from: '2026-01-01',
      to: '2026-12-30',
      groupBy: 'Month',
    });
  });

  it('counts inclusive days and rejects reversed ranges', () => {
    expect(rangeDays('2026-12-01', '2026-12-31')).toBe(31);
    expect(rangeDays('2026-12-02', '2026-12-01')).toBe(0);
    expect(rangeDays('', '2026-12-01')).toBe(0);
  });

  it('rounds shares and handles an empty total', () => {
    expect(share(1, 3)).toBe(33);
    expect(share(5, 0)).toBe(0);
  });
});
