import { layout, minutesAt, visibleRange } from './calendar-layout';
import { CalendarDay } from './calendar.models';

const day = (overrides: Partial<CalendarDay> = {}): CalendarDay => ({
  date: '2026-12-01',
  timeZone: 'Asia/Jerusalem',
  staff: [
    {
      id: 's1',
      fullName: 'Dana Levi',
      firstName: 'Dana',
      calendarColor: '#C2185B',
      workingHours: [{ start: '09:30:00', end: '17:00:00' }],
      timeOff: [],
    },
    {
      id: 's2',
      fullName: 'Noa Cohen',
      firstName: 'Noa',
      calendarColor: '#7B1FA2',
      workingHours: [{ start: '10:00:00', end: '19:15:00' }],
      timeOff: [],
    },
  ],
  appointments: [],
  ...overrides,
});

describe('calendar layout', () => {
  it("shows whole hours covering everyone's working time", () => {
    expect(visibleRange(day())).toEqual({ start: 9 * 60, end: 20 * 60 });
  });

  it('falls back to 09–18 on a day nobody works', () => {
    expect(visibleRange(day({ staff: [] }))).toEqual({ start: 540, end: 1080 });
  });

  it('positions blocks by time', () => {
    const [block] = layout(
      [{ start: '10:30:00', end: '11:15:00' }],
      { start: 540, end: 1080 },
      2,
      (x) => x,
    );
    expect(block.top).toBe(90 * 2);
    expect(block.height).toBe(45 * 2);
    expect(block.lanes).toBe(1);
  });

  it('puts overlapping blocks side by side', () => {
    const blocks = layout(
      [
        { start: '10:00:00', end: '11:00:00' },
        { start: '10:30:00', end: '11:30:00' },
        { start: '12:00:00', end: '12:30:00' },
      ],
      { start: 540, end: 1080 },
      1,
      (x) => x,
    );
    expect(blocks.map((b) => [b.lane, b.lanes])).toEqual([
      [0, 2],
      [1, 2],
      [0, 1],
    ]);
  });

  it('maps a click position to a 15-minute grid time', () => {
    expect(minutesAt(100, { start: 540, end: 1080 }, 2)).toBe(540 + 45); // 50 min → 09:45
    expect(minutesAt(-10, { start: 540, end: 1080 }, 2)).toBe(540);
  });
});
