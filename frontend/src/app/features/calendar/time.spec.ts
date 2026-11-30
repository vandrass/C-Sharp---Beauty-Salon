import { addDays, fromMinutes, hhmm, toMinutes } from './time';

describe('calendar time helpers', () => {
  it('converts between "HH:mm" and minutes', () => {
    expect(toMinutes('09:30:00')).toBe(570);
    expect(fromMinutes(570)).toBe('09:30');
    expect(hhmm('17:05:00')).toBe('17:05');
  });

  it('adds days across month and year ends', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
  });
});
