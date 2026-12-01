import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ExportFormat, ReportQuery, RevenueReport } from './reports.models';

@Injectable({ providedIn: 'root' })
export class ReportsApi {
  private readonly http = inject(HttpClient);

  revenue(q: ReportQuery): Observable<RevenueReport> {
    return this.http.get<RevenueReport>('/api/v1/reports/revenue', { params: { ...q } });
  }

  /** Same-origin download link (the auth cookie is sent automatically). */
  exportUrl(q: ReportQuery, format: ExportFormat): string {
    const params = new HttpParams({ fromObject: { ...q, format } });
    return `/api/v1/reports/revenue/export?${params.toString()}`;
  }
}
