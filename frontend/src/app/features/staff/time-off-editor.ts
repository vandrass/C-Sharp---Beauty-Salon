import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { catchError, firstValueFrom, of, switchMap } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { asDate, hhmm, today } from '../calendar/time';
import { TimeOff, TimeOffApi } from './time-off-api';

const validRange: ValidatorFn = (group) => {
  const v = group.value as {
    startDate: string;
    endDate: string;
    allDay: boolean;
    startTime: string;
    endTime: string;
  };
  if (!v.startDate || !v.endDate) {
    return null;
  }
  const start = `${v.startDate} ${v.allDay ? '00:00' : v.startTime}`;
  const end = `${v.endDate} ${v.allDay ? '23:59' : v.endTime}`;
  return start < end ? null : { range: true };
};

/** Vacations, sick days and other absences. Booking is blocked during time off. */
@Component({
  selector: 'app-time-off-editor',
  imports: [
    TranslatePipe,
    DatePipe,
    RouterLink,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatIconModule,
    MatSlideToggleModule,
  ],
  templateUrl: './time-off-editor.html',
  styleUrl: './time-off-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimeOffEditor {
  private readonly api = inject(TimeOffApi);
  private readonly snackBar = inject(MatSnackBar);

  readonly staffId = input.required<string>();
  readonly readonly = input(false);

  readonly items = signal<TimeOff[]>([]);
  readonly adding = signal(false);
  readonly saving = signal(false);
  readonly hhmm = hhmm;
  readonly asDate = asDate;

  readonly form = inject(FormBuilder).nonNullable.group(
    {
      startDate: [today(), Validators.required],
      endDate: [today(), Validators.required],
      allDay: [true],
      startTime: ['09:00'],
      endTime: ['13:00'],
      reason: ['', Validators.maxLength(200)],
    },
    { validators: validRange },
  );

  constructor() {
    toObservable(this.staffId)
      .pipe(switchMap((id) => this.api.list(id).pipe(catchError(() => of([] as TimeOff[])))))
      .subscribe((items) => this.items.set(items));
  }

  async add(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.saving.set(true);
    try {
      const created = await firstValueFrom(
        this.api.create(this.staffId(), {
          startDate: v.startDate,
          endDate: v.endDate,
          startTime: v.allDay ? null : v.startTime,
          endTime: v.allDay ? null : v.endTime,
          reason: v.reason.trim() || null,
        }),
      );
      this.items.update((list) =>
        [...list, created].sort((a, b) => a.startDate.localeCompare(b.startDate)),
      );
      this.adding.set(false);
      this.form.reset();
      this.snackBar.open(
        created.conflictingAppointments
          ? translate('timeOff.savedConflicts', { count: created.conflictingAppointments })
          : translate('timeOff.saved'),
        translate('common.ok'),
        { duration: created.conflictingAppointments ? 8000 : 3000 },
      );
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    } finally {
      this.saving.set(false);
    }
  }

  async remove(item: TimeOff): Promise<void> {
    try {
      await firstValueFrom(this.api.delete(this.staffId(), item.id));
      this.items.update((list) => list.filter((t) => t.id !== item.id));
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    }
  }
}
