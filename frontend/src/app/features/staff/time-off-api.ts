import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface TimeOff {
  id: string;
  startDate: string;
  endDate: string;
  startTime: string | null;
  endTime: string | null;
  allDay: boolean;
  reason: string | null;
  conflictingAppointments: number;
}

export interface CreateTimeOffRequest {
  startDate: string;
  endDate: string;
  startTime: string | null;
  endTime: string | null;
  reason: string | null;
}

@Injectable({ providedIn: 'root' })
export class TimeOffApi {
  private readonly http = inject(HttpClient);

  list(staffId: string): Observable<TimeOff[]> {
    return this.http.get<TimeOff[]>(`/api/v1/staff/${staffId}/time-off`);
  }

  create(staffId: string, request: CreateTimeOffRequest): Observable<TimeOff> {
    return this.http.post<TimeOff>(`/api/v1/staff/${staffId}/time-off`, request);
  }

  delete(staffId: string, id: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/staff/${staffId}/time-off/${id}`);
  }
}
