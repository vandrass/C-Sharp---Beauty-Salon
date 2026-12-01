import { changeVsLastMonth, greeting } from './dashboard.models';

describe('dashboard helpers', () => {
  it('compares with last month', () => {
    expect(changeVsLastMonth(1100, 1000)).toBe('+10%');
    expect(changeVsLastMonth(950, 1000)).toBe('−5%');
    expect(changeVsLastMonth(500, 0)).toBeNull();
  });

  it('greets by time of day', () => {
    expect(greeting(8)).toBe('Good morning');
    expect(greeting(13)).toBe('Good afternoon');
    expect(greeting(20)).toBe('Good evening');
  });
});
