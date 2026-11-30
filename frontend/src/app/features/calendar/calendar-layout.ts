import { CalendarDay } from './calendar.models';
import { toMinutes } from './time';

export interface DayRange {
  start: number; // minutes since midnight
  end: number;
}

export interface Positioned<T> {
  item: T;
  top: number;
  height: number;
  /** 0-based lane and lane count, for blocks that overlap (e.g. a no-show and a new booking). */
  lane: number;
  lanes: number;
}

const DEFAULT_RANGE: DayRange = { start: 9 * 60, end: 18 * 60 };

/** Visible hours: everything anyone works or is booked, rounded out to whole hours. */
export function visibleRange(day: CalendarDay): DayRange {
  const starts = [
    ...day.staff.flatMap((s) => s.workingHours.map((w) => toMinutes(w.start))),
    ...day.appointments.map((a) => toMinutes(a.start)),
  ];
  const ends = [
    ...day.staff.flatMap((s) => s.workingHours.map((w) => toMinutes(w.end))),
    ...day.appointments.map((a) => (a.end < a.start ? 24 * 60 : toMinutes(a.end))),
  ];
  if (starts.length === 0) {
    return DEFAULT_RANGE;
  }
  return {
    start: Math.floor(Math.min(...starts) / 60) * 60,
    end: Math.min(24 * 60, Math.ceil(Math.max(...ends) / 60) * 60),
  };
}

/** Absolute position (px) of [start, end) inside the day column, with lanes for overlaps. */
export function layout<T>(
  items: T[],
  range: DayRange,
  pxPerMinute: number,
  times: (item: T) => { start: string; end: string },
): Positioned<T>[] {
  const spans = items
    .map((item) => {
      const t = times(item);
      const start = Math.max(range.start, toMinutes(t.start));
      const rawEnd = t.end < t.start ? 24 * 60 : toMinutes(t.end);
      const end = Math.min(range.end, rawEnd);
      return { item, start, end };
    })
    .filter((s) => s.end > s.start)
    .sort((a, b) => a.start - b.start || b.end - a.end);

  // Greedy lane assignment within clusters of overlapping blocks.
  const result: Positioned<T>[] = [];
  let cluster: { span: (typeof spans)[number]; lane: number }[] = [];
  let clusterEnd = -1;
  const flush = () => {
    const lanes = Math.max(1, ...cluster.map((c) => c.lane + 1));
    for (const c of cluster) {
      result.push({
        item: c.span.item,
        top: (c.span.start - range.start) * pxPerMinute,
        height: Math.max((c.span.end - c.span.start) * pxPerMinute, 18),
        lane: c.lane,
        lanes,
      });
    }
    cluster = [];
  };

  for (const span of spans) {
    if (span.start >= clusterEnd) {
      flush();
      clusterEnd = span.end;
    }
    const laneEnds = new Map<number, number>();
    for (const c of cluster) {
      laneEnds.set(c.lane, Math.max(laneEnds.get(c.lane) ?? 0, c.span.end));
    }
    let lane = 0;
    while ((laneEnds.get(lane) ?? -1) > span.start) {
      lane++;
    }
    cluster.push({ span, lane });
    clusterEnd = Math.max(clusterEnd, span.end);
  }
  flush();
  return result;
}

/** Minutes since midnight at a vertical pixel offset, rounded down to the grid step. */
export function minutesAt(
  offsetY: number,
  range: DayRange,
  pxPerMinute: number,
  step = 15,
): number {
  const raw = range.start + offsetY / pxPerMinute;
  return Math.min(range.end - step, Math.max(range.start, Math.floor(raw / step) * step));
}
