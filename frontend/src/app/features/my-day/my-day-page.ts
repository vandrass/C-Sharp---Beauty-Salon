import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, filter, merge, of, switchMap, tap } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { DurationPipe } from '../../shared/duration.pipe';
import { PhonePipe } from '../../shared/phone.pipe';
import { CalendarApi, StatusAction } from '../calendar/calendar-api';
import { CalendarLive } from '../calendar/calendar-live';
import { Appointment, STATUS_LABELS } from '../calendar/calendar.models';
import { addDays, asDate, hhmm, nowMinutes, toMinutes, today } from '../calendar/time';

export interface MyDay {
  date: string;
  staffMemberId: string;
  staffName: string;
  appointments: Appointment[];
}

/** A stylist's own appointments for a day, made for a phone: big rows, one tap to check in or complete. */
@Component({
  selector: 'app-my-day-page',
  imports: [
    TranslatePipe,
    DatePipe,
    PhonePipe,
    DurationPipe,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './my-day-page.html',
  styleUrl: './my-day-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyDayPage {
  private readonly http = inject(HttpClient);
  private readonly calendar = inject(CalendarApi);
  private readonly live = inject(CalendarLive);
  private readonly snackBar = inject(MatSnackBar);

  readonly hhmm = hhmm;
  readonly asDate = asDate;
  readonly labels = STATUS_LABELS;
  readonly liveConnected = this.live.connected;

  readonly date = signal(today());
  readonly day = signal<MyDay | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly busyId = signal<string | null>(null);
  private readonly reload = signal(0);

  readonly isToday = computed(() => this.date() === today());
  readonly done = computed(
    () => this.day()?.appointments.filter((a) => a.status === 'Completed').length ?? 0,
  );

  constructor() {
    void this.live.start();
    inject(DestroyRef).onDestroy(() => void this.live.stop());

    merge(
      toObservable(this.date),
      toObservable(this.reload),
      this.live.changed$.pipe(filter((dates) => dates.length === 0 || dates.includes(this.date()))),
    )
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set(null);
        }),
        switchMap(() =>
          this.http.get<MyDay>('/api/v1/my/day', { params: { date: this.date() } }).pipe(
            catchError((e: unknown) => {
              this.error.set(errorMessage(e, translate('myDay.couldNotLoad')));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((day) => {
        this.day.set(day);
        this.loading.set(false);
      });
  }

  move(days: number): void {
    this.date.update((d) => (days === 0 ? today() : addDays(d, days)));
  }

  /** No-show only once the start time has passed (same rule as the server). */
  hasStarted(a: Appointment): boolean {
    return a.date < today() || (a.date === today() && toMinutes(a.start) <= nowMinutes());
  }

  act(a: Appointment, action: StatusAction): void {
    this.busyId.set(a.id);
    this.calendar.changeStatus(a.id, action).subscribe({
      next: (updated) => {
        this.busyId.set(null);
        this.day.update((d) =>
          d
            ? { ...d, appointments: d.appointments.map((x) => (x.id === updated.id ? updated : x)) }
            : d,
        );
        this.snackBar.open(
          translate('appt.statusChanged', {
            name: updated.customerName,
            status: this.labels[updated.status],
          }),
          undefined,
          {
            duration: 2500,
          },
        );
      },
      error: (e: unknown) => {
        this.busyId.set(null);
        this.snackBar.open(
          errorMessage(e, translate('appt.couldNotUpdate')),
          translate('common.ok'),
          {
            duration: 5000,
          },
        );
        this.reload.update((n) => n + 1);
      },
    });
  }
}
