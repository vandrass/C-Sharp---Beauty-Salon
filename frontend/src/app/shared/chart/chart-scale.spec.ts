import { axisLabel, columnPath, labelEvery, niceTicks } from './chart-scale';

describe('chart scale', () => {
  it('makes clean ticks that cover the maximum', () => {
    expect(niceTicks(870)).toEqual([0, 250, 500, 750, 1000]);
    expect(niceTicks(100).at(-1)).toBeGreaterThanOrEqual(100);
    expect(niceTicks(0)).toEqual([0, 1]);
    expect(niceTicks(3.2)).toEqual([0, 1, 2, 3, 4]);
  });

  it('uses full numbers under 10,000 and compact ones above', () => {
    expect(axisLabel(2000, 8000)).toBe('2,000');
    expect(axisLabel(20000, 40000)).toBe('20K');
  });

  it('thins x labels so they fit', () => {
    expect(labelEvery(7, 700)).toBe(1);
    expect(labelEvery(31, 320)).toBe(7);
    expect(labelEvery(0, 300)).toBe(1);
  });

  it('draws a column with a rounded top and nothing for zero', () => {
    expect(columnPath(10, 20, 24, 100)).toContain('Q10,20 14,20');
    expect(columnPath(10, 20, 24, 0)).toBe('');
  });
});
