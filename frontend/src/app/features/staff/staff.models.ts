import { DayName } from '../../shared/settings';

export interface WorkingPeriod {
  day: DayName;
  start: string; // "09:00:00"
  end: string;
}

export interface StaffSummary {
  id: string;
  firstName: string;
  lastName: string;
  fullName: string;
  jobTitle: string | null;
  phone: string | null;
  email: string | null;
  calendarColor: string;
  weeklyMinutes: number;
  serviceCount: number;
  isArchived: boolean;
  version: number;
}

export interface StaffMember extends Omit<StaffSummary, 'serviceCount'> {
  workingHours: WorkingPeriod[];
  serviceIds: string[];
}

export interface SaveStaffRequest {
  firstName: string;
  lastName: string;
  jobTitle: string | null;
  phone: string | null;
  email: string | null;
  calendarColor: string;
}

/** Calendar colours that read well on light and dark backgrounds. */
export const STAFF_COLORS = [
  '#C2185B',
  '#7B1FA2',
  '#512DA8',
  '#1976D2',
  '#00897B',
  '#388E3C',
  '#F57C00',
  '#5D4037',
] as const;

export const STAFF_RULES = {
  nameMaxLength: 50,
  jobTitleMaxLength: 60,
  maxPeriodsPerDay: 3,
  timeStepMinutes: 5,
} as const;
