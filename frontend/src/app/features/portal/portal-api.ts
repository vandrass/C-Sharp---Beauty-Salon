import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import {
  MyAppointment,
  MyAppointments,
  PublicSalon,
  PublicService,
  PublicSlots,
} from './portal.models';

@Injectable({ providedIn: 'root' })
export class PortalApi {
  private readonly http = inject(HttpClient);

  /** Cached for the session: salon details and rules rarely change. */
  readonly salon$: Observable<PublicSalon> = this.http
    .get<PublicSalon>('/api/public/salon')
    .pipe(shareReplay(1));

  services(): Observable<PublicService[]> {
    return this.http.get<PublicService[]>('/api/public/services');
  }

  availability(
    serviceId: string,
    date: string,
    staffMemberId: string | null,
  ): Observable<PublicSlots> {
    const params: Record<string, string> = { serviceId, date };
    if (staffMemberId) params['staffMemberId'] = staffMemberId;
    return this.http.get<PublicSlots>('/api/public/availability', { params });
  }

  book(request: {
    serviceId: string;
    staffMemberId: string | null;
    date: string;
    startTime: string;
  }): Observable<MyAppointment> {
    return this.http.post<MyAppointment>('/api/portal/appointments', request);
  }

  mine(): Observable<MyAppointments> {
    return this.http.get<MyAppointments>('/api/portal/appointments');
  }

  cancel(id: string): Observable<void> {
    return this.http.post<void>(`/api/portal/appointments/${id}/cancel`, {});
  }
}
