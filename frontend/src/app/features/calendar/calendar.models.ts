export type AppointmentStatus =
  | 'Booked'
  | 'CheckedIn'
  | 'Completed'
  | 'Cancelled'
  | 'NoShow'
  /** Booked online while the salon approves bookings (ADR 0011); holds the slot. */
  | 'Requested';

/** Times are salon-local wall-clock values: "HH:mm:ss". Dates are "yyyy-MM-dd". */
export interface Appointment {
  id: string;
  customerId: string;
  customerName: string;
  customerPhone: string | null;
  staffMemberId: string;
  staffName: string;
  staffColor: string;
  serviceId: string;
  serviceName: string;
  durationMinutes: number;
  price: number;
  date: string;
  start: string;
  end: string;
  startsAt: string;
  endsAt: string;
  status: AppointmentStatus;
  notes: string | null;
  cancelReason: string | null;
  version: number;
  invoiceId?: string | null;
  invoiceNumber?: string | null;
}

export interface LocalRange {
  start: string;
  end: string;
}

export interface CalendarTimeOff extends LocalRange {
  id: string;
  reason: string | null;
}

export interface CalendarStaff {
  id: string;
  fullName: string;
  firstName: string;
  calendarColor: string;
  workingHours: LocalRange[];
  timeOff: CalendarTimeOff[];
}

export interface CalendarDay {
  date: string;
  timeZone: string;
  staff: CalendarStaff[];
  appointments: Appointment[];
}

export interface StaffSlots {
  staffMemberId: string;
  staffName: string;
  calendarColor: string;
  slots: string[];
}

export interface BookRequest {
  customerId: string;
  serviceId: string;
  staffMemberId: string;
  date: string;
  startTime: string;
  notes: string | null;
}

export const STATUS_LABELS: Record<AppointmentStatus, string> = {
  Booked: 'Booked',
  CheckedIn: 'Checked in',
  Completed: 'Completed',
  Cancelled: 'Cancelled',
  NoShow: 'No-show',
  Requested: 'Request',
};
