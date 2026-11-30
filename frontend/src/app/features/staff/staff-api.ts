import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SaveStaffRequest, StaffMember, StaffSummary, WorkingPeriod } from './staff.models';

@Injectable({ providedIn: 'root' })
export class StaffApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/staff';

  list(includeArchived = false): Observable<StaffSummary[]> {
    const params = includeArchived ? new HttpParams().set('includeArchived', true) : undefined;
    return this.http.get<StaffSummary[]>(this.baseUrl, { params });
  }

  get(id: string): Observable<StaffMember> {
    return this.http.get<StaffMember>(`${this.baseUrl}/${id}`);
  }

  create(request: SaveStaffRequest): Observable<StaffMember> {
    return this.http.post<StaffMember>(this.baseUrl, request);
  }

  update(id: string, request: SaveStaffRequest, version: number): Observable<StaffMember> {
    return this.http.put<StaffMember>(`${this.baseUrl}/${id}`, { ...request, version });
  }

  setWorkingHours(id: string, periods: WorkingPeriod[], version: number): Observable<StaffMember> {
    return this.http.put<StaffMember>(`${this.baseUrl}/${id}/working-hours`, { periods, version });
  }

  setServices(id: string, serviceIds: string[], version: number): Observable<StaffMember> {
    return this.http.put<StaffMember>(`${this.baseUrl}/${id}/services`, { serviceIds, version });
  }

  archive(id: string): Observable<StaffMember> {
    return this.http.post<StaffMember>(`${this.baseUrl}/${id}/archive`, {});
  }

  restore(id: string): Observable<StaffMember> {
    return this.http.post<StaffMember>(`${this.baseUrl}/${id}/restore`, {});
  }
}
