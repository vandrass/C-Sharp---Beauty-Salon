import { BreakpointObserver } from '@angular/cdk/layout';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  map,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { Paged } from '../../shared/paged';
import { asDate } from '../calendar/time';
import { BillingApi, InvoiceQuery } from './billing-api';
import { InvoiceSummary, invoiceState } from './billing.models';

type Filter = 'all' | 'drafts' | 'unpaid' | 'void';

const EMPTY: Paged<InvoiceSummary> = { items: [], page: 1, pageSize: 25, total: 0 };
const FILTERS: Record<Filter, InvoiceQuery> = {
  all: {},
  drafts: { status: 'Draft' },
  unpaid: { unpaid: true },
  void: { status: 'Void' },
};

@Component({
  selector: 'app-billing-page',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    DatePipe,
    FormsModule,
    RouterLink,
    MatTableModule,
    MatCardModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatPaginatorModule,
    MatProgressBarModule,
  ],
  templateUrl: './billing-page.html',
  styleUrl: './billing-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BillingPage {
  private readonly api = inject(BillingApi);
  private readonly router = inject(Router);

  readonly state = invoiceState;
  readonly asDate = asDate;
  readonly columns = ['number', 'customer', 'date', 'total', 'balance', 'state'];
  readonly isWide = toSignal(
    inject(BreakpointObserver)
      .observe('(min-width: 768px)')
      .pipe(map((s) => s.matches)),
    { initialValue: true },
  );

  /** `/billing?filter=unpaid` (linked from the dashboard). */
  readonly filter = signal<Filter>(
    (Object.keys(FILTERS) as Filter[]).find(
      (f) => f === inject(ActivatedRoute).snapshot.queryParamMap.get('filter'),
    ) ?? 'all',
  );
  readonly search = signal('');
  readonly page = signal(1);
  readonly pageSize = signal(25);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly result = toSignal(
    combineLatest([
      toObservable(this.filter),
      toObservable(this.search).pipe(debounceTime(250), distinctUntilChanged()),
      toObservable(this.page),
      toObservable(this.pageSize),
    ]).pipe(
      debounceTime(0),
      tap(() => {
        this.loading.set(true);
        this.error.set(null);
      }),
      switchMap(([filter, search, page, pageSize]) =>
        this.api.list({ ...FILTERS[filter], search, page, pageSize }).pipe(
          catchError((e: unknown) => {
            this.error.set(errorMessage(e, translate('billing.couldNotLoad')));
            return of(EMPTY);
          }),
        ),
      ),
      tap(() => this.loading.set(false)),
    ),
    { initialValue: EMPTY },
  );
  readonly invoices = computed(() => this.result().items);

  setFilter(filter: Filter): void {
    this.filter.set(filter);
    this.page.set(1);
  }

  onSearch(value: string): void {
    this.search.set(value);
    this.page.set(1);
  }

  onPage(e: PageEvent): void {
    this.pageSize.set(e.pageSize);
    this.page.set(e.pageIndex + 1);
  }

  open(invoice: InvoiceSummary): void {
    void this.router.navigate(['/billing', invoice.id]);
  }
}
