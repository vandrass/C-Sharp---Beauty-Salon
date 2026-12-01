import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Paged } from '../../shared/paged';
import { Appointment } from '../calendar/calendar.models';
import {
  DiscountType,
  Invoice,
  InvoiceStatus,
  InvoiceSummary,
  PaymentMethod,
} from './billing.models';

export interface InvoiceQuery {
  status?: InvoiceStatus | null;
  unpaid?: boolean;
  search?: string;
  page?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class BillingApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/invoices';

  list(q: InvoiceQuery = {}): Observable<Paged<InvoiceSummary>> {
    let params = new HttpParams().set('page', q.page ?? 1).set('pageSize', q.pageSize ?? 25);
    if (q.status) params = params.set('status', q.status);
    if (q.unpaid) params = params.set('unpaid', true);
    if (q.search?.trim()) params = params.set('search', q.search.trim());
    return this.http.get<Paged<InvoiceSummary>>(this.base, { params });
  }

  get(id: string): Observable<Invoice> {
    return this.http.get<Invoice>(`${this.base}/${id}`);
  }

  billable(customerId: string, date?: string): Observable<Appointment[]> {
    let params = new HttpParams().set('customerId', customerId);
    if (date) params = params.set('date', date);
    return this.http.get<Appointment[]>('/api/v1/appointments/billable', { params });
  }

  create(appointmentIds: string[]): Observable<Invoice> {
    return this.http.post<Invoice>(this.base, { appointmentIds });
  }

  setDiscount(invoice: Invoice, type: DiscountType, value: number): Observable<Invoice> {
    return this.http.put<Invoice>(`${this.base}/${invoice.id}/discount`, {
      type,
      value,
      version: invoice.version,
    });
  }

  issue(invoice: Invoice): Observable<Invoice> {
    return this.http.post<Invoice>(`${this.base}/${invoice.id}/issue`, {
      version: invoice.version,
    });
  }

  pay(
    id: string,
    method: PaymentMethod,
    amount: number,
    reference: string | null,
  ): Observable<Invoice> {
    return this.http.post<Invoice>(`${this.base}/${id}/payments`, { method, amount, reference });
  }

  refund(id: string, method: PaymentMethod, amount: number, reason: string): Observable<Invoice> {
    return this.http.post<Invoice>(`${this.base}/${id}/refunds`, { method, amount, reason });
  }

  /** Queues the receipt email; `to` defaults to the customer's address. */
  email(id: string, to: string | null): Observable<void> {
    return this.http.post<void>(`${this.base}/${id}/email`, { to });
  }

  void(id: string, reason: string | null): Observable<Invoice> {
    return this.http.post<Invoice>(`${this.base}/${id}/void`, { reason });
  }

  deleteDraft(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/${id}`);
  }

  pdfUrl(id: string): string {
    return `${this.base}/${id}/pdf`;
  }
}
