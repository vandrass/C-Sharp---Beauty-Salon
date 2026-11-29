import { fromWeek, toWeek, validateDay, weeklyMinutes } from './working-hours';

describe('working hours', () => {
  it('round-trips API periods through the editable week', () => {
    const periods = [
      { day: 'Sunday' as const, start: '14:00:00', end: '18:00:00' },
      { day: 'Sunday' as const, start: '09:00:00', end: '13:00:00' },
      { day: 'Friday' as const, start: '09:00:00', end: '14:00:00' },
    ];

    const week = toWeek(periods);

    expect(week.Sunday).toEqual([
      { start: '09:00', end: '13:00' },
      { start: '14:00', end: '18:00' },
    ]);
    expect(week.Monday).toEqual([]);
    expect(fromWeek(week)).toEqual([
      { day: 'Sunday', start: '09:00:00', end: '13:00:00' },
      { day: 'Sunday', start: '14:00:00', end: '18:00:00' },
      { day: 'Friday', start: '09:00:00', end: '14:00:00' },
    ]);
    expect(weeklyMinutes(week)).toBe(13 * 60);
  });

  it.each([
    [[{ start: '10:00', end: '09:00' }], 'Start must be before end.'],
    [[{ start: '09:07', end: '12:00' }], 'Use 5-minute steps.'],
    [
      [
        { start: '09:00', end: '13:00' },
        { start: '12:00', end: '15:00' },
      ],
      'Periods overlap.',
    ],
    [[{ start: '', end: '12:00' }], 'Enter both start and end time.'],
  ])('rejects %j', (ranges, message) => {
    expect(validateDay(ranges)).toBe(message);
  });

  it('accepts back-to-back periods', () => {
    expect(
      validateDay([
        { start: '09:00', end: '13:00' },
        { start: '13:00', end: '17:00' },
      ]),
    ).toBeNull();
  });
});
