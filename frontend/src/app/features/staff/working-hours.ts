import { DayName, WEEK_DAYS } from '../../shared/settings';
import { STAFF_RULES, WorkingPeriod } from './staff.models';

/** One editable time range, "HH:mm". */
export interface TimeRange {
  start: string;
  end: string;
}

export type Week = Record<DayName, TimeRange[]>;

const hhmm = (time: string) => time.slice(0, 5);

export const toMinutes = (time: string): number => {
  const [h, m] = time.split(':').map(Number);
  return h * 60 + m;
};

export function emptyWeek(): Week {
  return Object.fromEntries(WEEK_DAYS.map((d) => [d, []])) as unknown as Week;
}

/** API periods → editable week (grouped by day, sorted). */
export function toWeek(periods: WorkingPeriod[]): Week {
  const week = emptyWeek();
  for (const p of periods) {
    week[p.day].push({ start: hhmm(p.start), end: hhmm(p.end) });
  }
  for (const day of WEEK_DAYS) {
    week[day].sort((a, b) => toMinutes(a.start) - toMinutes(b.start));
  }
  return week;
}

/** Editable week → API periods, in week order. */
export function fromWeek(week: Week): WorkingPeriod[] {
  return WEEK_DAYS.flatMap((day) =>
    week[day].map((r) => ({ day, start: `${r.start}:00`, end: `${r.end}:00` })),
  );
}

/** Same rules as the backend (StaffMember.SetWorkingHours); returns a message or null. */
export function validateDay(ranges: TimeRange[]): string | null {
  if (ranges.length > STAFF_RULES.maxPeriodsPerDay) {
    return `At most ${STAFF_RULES.maxPeriodsPerDay} periods per day.`;
  }
  for (const r of ranges) {
    if (!r.start || !r.end) {
      return 'Enter both start and end time.';
    }
    if (toMinutes(r.start) >= toMinutes(r.end)) {
      return 'Start must be before end.';
    }
    if (
      toMinutes(r.start) % STAFF_RULES.timeStepMinutes ||
      toMinutes(r.end) % STAFF_RULES.timeStepMinutes
    ) {
      return `Use ${STAFF_RULES.timeStepMinutes}-minute steps.`;
    }
  }
  const sorted = [...ranges].sort((a, b) => toMinutes(a.start) - toMinutes(b.start));
  for (let i = 1; i < sorted.length; i++) {
    if (toMinutes(sorted[i].start) < toMinutes(sorted[i - 1].end)) {
      return 'Periods overlap.';
    }
  }
  return null;
}

export function weeklyMinutes(week: Week): number {
  return WEEK_DAYS.reduce(
    (sum, day) =>
      sum +
      week[day].reduce((daySum, r) => {
        const length = toMinutes(r.end) - toMinutes(r.start);
        return daySum + (length > 0 ? length : 0);
      }, 0),
    0,
  );
}
