import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SalonService, SaveServiceRequest } from './service.models';

/** Typed client for /api/v1/services. */
@Injectable({ providedIn: 'root' })
export class ServicesApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/services';

  list(options: { search?: string; includeArchived?: boolean } = {}): Observable<SalonService[]> {
    let params = new HttpParams();
    if (options.search?.trim()) {
      params = params.set('search', options.search.trim());
    }
    if (options.includeArchived) {
      params = params.set('includeArchived', true);
    }
    return this.http.get<SalonService[]>(this.baseUrl, { params });
  }

  create(request: SaveServiceRequest): Observable<SalonService> {
    return this.http.post<SalonService>(this.baseUrl, request);
  }

  update(id: string, request: SaveServiceRequest, version: number): Observable<SalonService> {
    return this.http.put<SalonService>(`${this.baseUrl}/${id}`, { ...request, version });
  }

  archive(id: string): Observable<SalonService> {
    return this.http.post<SalonService>(`${this.baseUrl}/${id}/archive`, {});
  }

  restore(id: string): Observable<SalonService> {
    return this.http.post<SalonService>(`${this.baseUrl}/${id}/restore`, {});
  }
}
