import { CurrencyPipe, DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  LOCALE_ID,
  computed,
  inject,
  signal,
} from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { catchError, debounceTime, map, of, switchMap, tap } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { Key, TranslatePipe, translate } from '../../core/i18n/i18n';
import { BarChart, BarDatum } from '../../shared/chart/bar-chart';
import { asDate, today } from '../calendar/time';
import { ReportsApi } from './reports-api';
import {
  ExportFormat,
  MAX_RANGE_DAYS,
  PRESET_LABELS,
  RangePreset,
  ReportGrouping,
  ReportQuery,
  RevenueReport,
  presetRange,
  rangeDays,
  share,
} from './reports.models';

@Component({
  selector: 'app-reports-page',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    FormsModule,
    BarChart,
    MatButtonModule,
    MatButtonToggleModule,
    MatCardModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatProgressBarModule,
    MatSelectModule,
  ],
  templateUrl: './reports-page.html',
  styleUrl: './reports-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReportsPage {
  private readonly api = inject(ReportsApi);
  private readonly currency = new CurrencyPipe(inject(LOCALE_ID));
  private readonly date = new DatePipe(inject(LOCALE_ID));

  readonly presets = Object.entries(PRESET_LABELS) as [RangePreset, string][];
  readonly share = share;
  readonly asDate = asDate;

  readonly preset = signal<RangePreset>('last30');
  readonly query = signal<ReportQuery>(presetRange('last30', today()));
  readonly showTable = signal(false);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly rangeError = computed(() => {
    const { from, to } = this.query();
    const days = rangeDays(from, to);
    if (days === 0) {
      return translate('reports.endBeforeStart');
    }
    return days > MAX_RANGE_DAYS ? translate('reports.tooLong', { days: MAX_RANGE_DAYS }) : null;
  });

  readonly report = toSignal(
    toObservable(this.query).pipe(
      debounceTime(150),
      tap(() => {
        this.loading.set(true);
        this.error.set(null);
      }),
      switchMap((q) =>
        this.rangeError()
          ? of(null)
          : this.api.revenue(q).pipe(
              catchError((e: unknown) => {
                this.error.set(errorMessage(e, translate('reports.couldNotLoad')));
                return of(null);
              }),
            ),
      ),
      tap(() => this.loading.set(false)),
      map((r) => r as RevenueReport | null),
    ),
    { initialValue: null },
  );

  readonly average = computed(() => {
    const r = this.report();
    return r && r.invoices > 0 ? r.revenue / r.invoices : 0;
  });

  readonly chartTitle = computed(() => translate(`reports.per.${this.query().groupBy}`));

  readonly bars = computed<BarDatum[]>(() => {
    const r = this.report();
    if (!r) {
      return [];
    }
    return r.periods.map((p) => ({
      key: p.start,
      label: this.periodLabel(p.start, r.grouping, true),
      title: this.periodLabel(p.start, r.grouping, false),
      value: p.revenue,
      detail: `${p.invoices} invoice${p.invoices === 1 ? '' : 's'}`,
    }));
  });

  readonly money = (value: number): string =>
    this.currency.transform(value, this.report()?.currency ?? 'ILS', 'symbol', '1.0-0') ??
    String(value);

  setPreset(preset: RangePreset): void {
    this.preset.set(preset);
    if (preset !== 'custom') {
      this.query.set(presetRange(preset, today()));
    }
  }

  setRange(part: 'from' | 'to', value: string): void {
    this.preset.set('custom');
    this.query.update((q) => ({ ...q, [part]: value }));
  }

  setGrouping(groupBy: ReportGrouping): void {
    this.query.update((q) => ({ ...q, groupBy }));
  }

  exportUrl(format: ExportFormat): string {
    return this.api.exportUrl(this.query(), format);
  }

  periodHeading(grouping: ReportGrouping): Key {
    return grouping === 'Week' ? 'reports.weekStarting' : `reports.${grouping}`;
  }

  periodLabel(start: string, grouping: ReportGrouping, short: boolean): string {
    const d = asDate(start);
    switch (grouping) {
      case 'Month':
        return this.date.transform(d, short ? 'MMM' : 'MMMM y') ?? start;
      case 'Week':
        return short
          ? (this.date.transform(d, 'd MMM') ?? start)
          : translate('reports.weekOf', { date: this.date.transform(d, 'd MMM y') });
      default:
        return this.date.transform(d, short ? 'd MMM' : 'EEEE, d MMM y') ?? start;
    }
  }
}
