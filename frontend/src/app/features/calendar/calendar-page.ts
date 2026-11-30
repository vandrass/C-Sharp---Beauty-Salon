import { BreakpointObserver } from '@angular/cdk/layout';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router } from '@angular/router';
import { catchError, filter, interval, map, merge, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { AppointmentDialog } from './appointment-dialog';
import { BookingDialog, BookingDialogData } from './booking-dialog';
import { CalendarApi } from './calendar-api';
import { CalendarLive } from './calendar-live';
import { DayRange, layout, minutesAt, visibleRange } from './calendar-layout';
import { Appointment, CalendarDay, CalendarStaff, STATUS_LABELS } from './calendar.models';
import { addDays, asDate, fromMinutes, hhmm, nowMinutes, toMinutes, today } from './time';

/** 1.2 px per minute: an hour is 72 px, a 15-minute slot 18 px. */
const PX_PER_MINUTE = 1.2;

@Component({
  selector: 'app-calendar-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatButtonToggleModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
    MatTooltipModule,
  ],
  templateUrl: './calendar-page.html',
  styleUrl: './calendar-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CalendarPage {
  private readonly api = inject(CalendarApi);
  private readonly live = inject(CalendarLive);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  /** `?date=yyyy-MM-dd` (bound from the route); today when absent. */
  readonly date = input<string | undefined>();

  readonly canManage = inject(AuthService).canManageSchedule;
  readonly liveConnected = this.live.connected;
  readonly labels = STATUS_LABELS;
  readonly ppm = PX_PER_MINUTE;
  readonly hhmm = hhmm;
  readonly hourLabel = fromMinutes;
  readonly asDate = asDate;

  readonly selectedDate = computed(() => this.date() ?? today());
  readonly isToday = computed(() => this.selectedDate() === today());
  readonly day = signal<CalendarDay | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  private readonly reload = signal(0);
  private readonly clock = toSignal(interval(60_000), { initialValue: 0 }); // moves the "now" line

  /** On phones only one staff member is shown at a time. */
  readonly isWide = toSignal(
    inject(BreakpointObserver)
      .observe('(min-width: 900px)')
      .pipe(map((s) => s.matches)),
    { initialValue: true },
  );
  readonly selectedStaffId = signal<string | null>(null);

  readonly range = computed<DayRange>(() => {
    const day = this.day();
    return day ? visibleRange(day) : { start: 9 * 60, end: 18 * 60 };
  });
  readonly hours = computed(() => {
    const { start, end } = this.range();
    return Array.from({ length: (end - start) / 60 }, (_, i) => start + i * 60);
  });
  readonly height = computed(() => (this.range().end - this.range().start) * PX_PER_MINUTE);

  readonly columns = computed(() => {
    const day = this.day();
    if (!day) {
      return [];
    }
    const range = this.range();
    const visible = this.isWide()
      ? day.staff
      : day.staff.filter((s) => s.id === (this.selectedStaffId() ?? day.staff[0]?.id));
    return visible.map((staff) => ({
      staff,
      working: layout(staff.workingHours, range, PX_PER_MINUTE, (w) => w),
      timeOff: layout(staff.timeOff, range, PX_PER_MINUTE, (t) => t),
      appointments: layout(
        day.appointments.filter((a) => a.staffMemberId === staff.id),
        range,
        PX_PER_MINUTE,
        (a) => ({
          // Appointments crossing midnight are clipped to this day.
          start: a.date === day.date ? a.start : '00:00:00',
          end: a.end,
        }),
      ),
    }));
  });

  readonly bookedCount = computed(
    () => this.day()?.appointments.filter((a) => a.status !== 'NoShow').length ?? 0,
  );

  readonly nowTop = computed(() => {
    this.clock();
    const minutes = nowMinutes();
    const { start, end } = this.range();
    return this.isToday() && minutes >= start && minutes <= end
      ? (minutes - start) * PX_PER_MINUTE
      : null;
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    void this.live.start();
    destroyRef.onDestroy(() => void this.live.stop());

    merge(
      toObservable(this.selectedDate),
      toObservable(this.reload),
      // Someone else changed this day (or we reconnected and may have missed something).
      this.live.changed$.pipe(
        filter((dates) => dates.length === 0 || dates.includes(this.selectedDate())),
      ),
    )
      .pipe(
        tap(() => this.error.set(null)),
        switchMap(() => {
          this.loading.set(true);
          return this.api.day(this.selectedDate()).pipe(
            catchError((e: unknown) => {
              this.error.set(errorMessage(e, 'Could not load the calendar.'));
              return of(null);
            }),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((day) => {
        this.day.set(day);
        this.loading.set(false);
      });
  }

  goTo(date: string): void {
    void this.router.navigate([], { queryParams: { date: date === today() ? null : date } });
  }

  shift(days: number): void {
    this.goTo(addDays(this.selectedDate(), days));
  }

  isWorking(staff: CalendarStaff, minutes: number): boolean {
    return staff.workingHours.some(
      (w) => toMinutes(w.start) <= minutes && minutes < toMinutes(w.end),
    );
  }

  onColumnClick(event: MouseEvent, staff: CalendarStaff): void {
    if (!this.canManage()) {
      return;
    }
    const column = event.currentTarget as HTMLElement;
    const minutes = minutesAt(
      event.clientY - column.getBoundingClientRect().top,
      this.range(),
      PX_PER_MINUTE,
    );
    if (!this.isWorking(staff, minutes)) {
      this.snackBar.open(
        `${staff.firstName} isn't working at ${fromMinutes(minutes)}.`,
        undefined,
        {
          duration: 2500,
        },
      );
      return;
    }
    this.book({ date: this.selectedDate(), staffMemberId: staff.id, time: fromMinutes(minutes) });
  }

  book(data: BookingDialogData = { date: this.selectedDate() }): void {
    this.dialog
      .open<BookingDialog, BookingDialogData, Appointment>(BookingDialog, {
        data,
        width: '620px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((booked) => {
        if (booked) {
          this.snackBar.open(
            `Booked ${booked.customerName} at ${hhmm(booked.start)} with ${booked.staffName}`,
            undefined,
            { duration: 3500 },
          );
          if (booked.date !== this.selectedDate()) {
            this.goTo(booked.date);
          } else {
            this.refresh();
          }
        }
      });
  }

  open(appointment: Appointment, event: Event): void {
    event.stopPropagation();
    this.dialog
      .open<AppointmentDialog, Appointment, boolean>(AppointmentDialog, {
        data: appointment,
        width: '480px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((changed) => changed && this.refresh());
  }

  refresh(): void {
    this.reload.update((n) => n + 1);
  }
}
