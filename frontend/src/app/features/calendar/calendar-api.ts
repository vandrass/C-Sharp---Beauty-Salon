import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Appointment, BookRequest, CalendarDay, StaffSlots } from './calendar.models';

export type StatusAction = 'check-in' | 'complete' | 'no-show';

@Injectable({ providedIn: 'root' })
export class CalendarApi {
  private readonly http = inject(HttpClient);

  day(date: string): Observable<CalendarDay> {
    return this.http.get<CalendarDay>('/api/v1/calendar', { params: { date } });
  }

  availability(query: {
    serviceId: string;
    date: string;
    staffMemberId?: string | null;
    customerId?: string | null;
    excludeAppointmentId?: string | null;
  }): Observable<StaffSlots[]> {
    let params = new HttpParams().set('serviceId', query.serviceId).set('date', query.date);
    for (const key of ['staffMemberId', 'customerId', 'excludeAppointmentId'] as const) {
      const value = query[key];
      if (value) {
        params = params.set(key, value);
      }
    }
    return this.http.get<StaffSlots[]>('/api/v1/availability', { params });
  }

  book(request: BookRequest): Observable<Appointment> {
    return this.http.post<Appointment>('/api/v1/appointments', request);
  }

  reschedule(
    id: string,
    change: { staffMemberId: string; date: string; startTime: string },
    version: number,
  ): Observable<Appointment> {
    return this.http.post<Appointment>(`/api/v1/appointments/${id}/reschedule`, {
      ...change,
      version,
    });
  }

  changeStatus(id: string, action: StatusAction): Observable<Appointment> {
    return this.http.post<Appointment>(`/api/v1/appointments/${id}/${action}`, {});
  }

  /** Accepts an online booking request. */
  confirm(id: string): Observable<Appointment> {
    return this.http.post<Appointment>(`/api/v1/appointments/${id}/confirm`, {});
  }

  /** Turns down an online booking request; the customer is emailed the reason. */
  decline(id: string, reason: string | null): Observable<Appointment> {
    return this.http.post<Appointment>(`/api/v1/appointments/${id}/decline`, { reason });
  }

  cancel(id: string, reason: string | null): Observable<Appointment> {
    return this.http.post<Appointment>(`/api/v1/appointments/${id}/cancel`, { reason });
  }
}
