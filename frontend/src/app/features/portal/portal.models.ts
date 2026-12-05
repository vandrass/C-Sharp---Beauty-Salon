import { AppointmentStatus } from '../calendar/calendar.models';
import { addDays } from '../calendar/time';

export interface BookingRules {
  enabled: boolean;
  maxDaysAhead: number;
  minNoticeMinutes: number;
  cancellationHours: number;
  requiresApproval: boolean;
  version: number;
}

export interface OpeningHours {
  day: string; // "Sunday"
  opens: string; // "09:00:00"
  closes: string;
}

export interface PublicSalon {
  name: string;
  address: string | null;
  phone: string | null;
  email: string | null;
  currency: string;
  timeZone: string;
  openingHours: OpeningHours[];
  booking: BookingRules;
}

export interface PublicService {
  id: string;
  name: string;
  description: string | null;
  durationMinutes: number;
  price: number;
  staff: { id: string; firstName: string }[];
}

export interface PublicSlots {
  date: string;
  staff: { staffMemberId: string; firstName: string; slots: string[] }[];
}

export interface MyAppointment {
  id: string;
  serviceName: string;
  date: string;
  startTime: string;
  endTime: string;
  staffFirstName: string;
  price: number;
  status: AppointmentStatus;
  canCancel: boolean;
  bookedOnline: boolean;
}

export interface MyAppointments {
  currency: string;
  cancellationHours: number;
  upcoming: MyAppointment[];
  past: MyAppointment[];
}

/** One bookable time: with "anyone", the first staff member free then (the server picks the same one). */
export interface TimeChoice {
  time: string; // "HH:mm:ss"
  staffMemberId: string;
  firstName: string;
}

/** Merges the staff columns into one list of times; with a chosen staff member only theirs. */
export function timeChoices(slots: PublicSlots | null, staffId: string | null): TimeChoice[] {
  const byTime = new Map<string, TimeChoice>();
  for (const s of slots?.staff ?? []) {
    if (staffId && s.staffMemberId !== staffId) continue;
    for (const time of s.slots) {
      if (!byTime.has(time))
        byTime.set(time, { time, staffMemberId: s.staffMemberId, firstName: s.firstName });
    }
  }
  return [...byTime.values()].sort((a, b) => a.time.localeCompare(b.time));
}

/** The next `count` days a customer may pick, limited by the salon's "how far ahead" rule. */
export function bookableDays(today: string, maxDaysAhead: number, count = 14): string[] {
  return Array.from({ length: Math.min(count, maxDaysAhead + 1) }, (_, i) => addDays(today, i));
}

/** Part of the day, to group a long list of times on a phone. */
export function partOfDay(time: string): 'morning' | 'afternoon' | 'evening' {
  const hour = Number(time.slice(0, 2));
  return hour < 12 ? 'morning' : hour < 17 ? 'afternoon' : 'evening';
}
