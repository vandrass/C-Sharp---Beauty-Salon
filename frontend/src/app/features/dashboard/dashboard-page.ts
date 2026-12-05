import { CurrencyPipe, DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  LOCALE_ID,
  computed,
  inject,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { HttpClient } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { catchError, of, tap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { BarChart, BarDatum } from '../../shared/chart/bar-chart';
import { STATUS_LABELS } from '../calendar/calendar.models';
import { asDate, hhmm } from '../calendar/time';
import { Dashboard, changeVsLastMonth, greeting } from './dashboard.models';

@Component({
  selector: 'app-dashboard-page',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    DatePipe,
    RouterLink,
    BarChart,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardPage {
  private readonly auth = inject(AuthService);
  private readonly currencyPipe = new CurrencyPipe(inject(LOCALE_ID));
  private readonly datePipe = new DatePipe(inject(LOCALE_ID));

  readonly user = this.auth.currentUser;
  readonly hasMyDay = this.auth.hasMyDay;
  readonly canBook = this.auth.canManageSchedule;
  readonly hhmm = hhmm;
  readonly asDate = asDate;
  readonly statusLabels = STATUS_LABELS;
  readonly greeting = greeting(new Date().getHours());

  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly dashboard = toSignal(
    inject(HttpClient)
      .get<Dashboard>('/api/v1/dashboard')
      .pipe(
        catchError((e: unknown) => {
          this.error.set(errorMessage(e, translate('dashboard.couldNotLoad')));
          return of(null);
        }),
        tap(() => this.loading.set(false)),
      ),
    { initialValue: null },
  );

  readonly firstName = computed(() => this.user()?.displayName.split(' ')[0] ?? '');

  readonly monthChange = computed(() => {
    const m = this.dashboard()?.money;
    return m ? changeVsLastMonth(m.revenueThisMonth, m.revenueLastMonthToDate) : null;
  });

  readonly last14 = computed<BarDatum[]>(
    () =>
      this.dashboard()?.money?.last14Days.map((d) => ({
        key: d.date,
        label: this.datePipe.transform(asDate(d.date), 'd') ?? d.date,
        title: this.datePipe.transform(asDate(d.date), 'EEE, d MMM') ?? d.date,
        value: d.revenue,
      })) ?? [],
  );

  readonly money = (value: number): string =>
    this.currencyPipe.transform(value, this.dashboard()?.currency ?? 'ILS', 'symbol', '1.0-0') ??
    String(value);
}
