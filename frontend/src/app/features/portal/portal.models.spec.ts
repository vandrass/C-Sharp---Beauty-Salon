import { bookableDays, partOfDay, timeChoices } from './portal.models';

describe('portal helpers', () => {
  const slots = {
    date: '2026-12-10',
    staff: [
      { staffMemberId: 'a', firstName: 'Dana', slots: ['09:00:00', '10:00:00'] },
      { staffMemberId: 'b', firstName: 'Noa', slots: ['09:00:00', '09:30:00'] },
    ],
  };

  it('merges staff times for "anyone", first staff member wins a shared time', () => {
    expect(timeChoices(slots, null)).toEqual([
      { time: '09:00:00', staffMemberId: 'a', firstName: 'Dana' },
      { time: '09:30:00', staffMemberId: 'b', firstName: 'Noa' },
      { time: '10:00:00', staffMemberId: 'a', firstName: 'Dana' },
    ]);
  });

  it('shows only the chosen staff member', () => {
    expect(timeChoices(slots, 'b').map((t) => t.time)).toEqual(['09:00:00', '09:30:00']);
    expect(timeChoices(null, null)).toEqual([]);
  });

  it('limits days to how far ahead the salon allows', () => {
    expect(bookableDays('2026-12-30', 60)).toHaveLength(14);
    expect(bookableDays('2026-12-30', 3)).toEqual([
      '2026-12-30',
      '2026-12-31',
      '2027-01-01',
      '2027-01-02',
    ]);
  });

  it('groups times by part of day', () => {
    expect(partOfDay('09:30:00')).toBe('Morning');
    expect(partOfDay('13:00:00')).toBe('Afternoon');
    expect(partOfDay('18:00:00')).toBe('Evening');
  });
});
