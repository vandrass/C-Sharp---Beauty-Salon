import { translate } from '../../core/i18n/i18n';
import { AppointmentStatus } from '../calendar/calendar.models';

export interface DashboardAppointments {
  total: number;
  booked: number;
  checkedIn: number;
  completed: number;
  noShow: number;
  cancelled: number;
}

export interface DashboardUpcoming {
  id: string;
  startTime: string;
  endTime: string;
  customerName: string;
  serviceName: string;
  staffName: string;
  staffColor: string;
  status: AppointmentStatus;
}

export interface DashboardMoney {
  revenueToday: number;
  revenueThisMonth: number;
  /** Same days of last month (1st … today's day number), for a fair comparison. */
  revenueLastMonthToDate: number;
  unpaidInvoices: number;
  unpaidBalance: number;
  last14Days: { date: string; revenue: number }[];
}

export interface Dashboard {
  date: string;
  currency: string;
  appointments: DashboardAppointments;
  upcoming: DashboardUpcoming[];
  /** Only for Owner and Manager. */
  money: DashboardMoney | null;
}

/** "+12%" / "−5%" vs the same days last month, or null when there is nothing to compare with. */
export function changeVsLastMonth(thisMonth: number, lastMonth: number): string | null {
  if (lastMonth <= 0) {
    return null;
  }
  const pct = Math.round(((thisMonth - lastMonth) / lastMonth) * 100);
  return `${pct >= 0 ? '+' : '−'}${Math.abs(pct)}%`;
}

export function greeting(hour: number): string {
  return translate(
    hour < 12
      ? 'dashboard.goodMorning'
      : hour < 18
        ? 'dashboard.goodAfternoon'
        : 'dashboard.goodEvening',
  );
}
