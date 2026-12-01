import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Paged } from '../../shared/paged';
import { Customer, SaveCustomerRequest } from './customer.models';

export interface CustomerQuery {
  search?: string;
  includeArchived?: boolean;
  page?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class CustomersApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/customers';

  list(query: CustomerQuery = {}): Observable<Paged<Customer>> {
    let params = new HttpParams()
      .set('page', query.page ?? 1)
      .set('pageSize', query.pageSize ?? 25);
    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (query.includeArchived) {
      params = params.set('includeArchived', true);
    }
    return this.http.get<Paged<Customer>>(this.baseUrl, { params });
  }

  create(request: SaveCustomerRequest): Observable<Customer> {
    return this.http.post<Customer>(this.baseUrl, request);
  }

  update(id: string, request: SaveCustomerRequest, version: number): Observable<Customer> {
    return this.http.put<Customer>(`${this.baseUrl}/${id}`, { ...request, version });
  }

  archive(id: string): Observable<Customer> {
    return this.http.post<Customer>(`${this.baseUrl}/${id}/archive`, {});
  }

  restore(id: string): Observable<Customer> {
    return this.http.post<Customer>(`${this.baseUrl}/${id}/restore`, {});
  }

  /** Same-origin download of everything stored about the customer (JSON). */
  exportUrl(id: string): string {
    return `${this.baseUrl}/${id}/export`;
  }

  anonymize(id: string): Observable<Customer> {
    return this.http.post<Customer>(`${this.baseUrl}/${id}/anonymize`, {});
  }
}
