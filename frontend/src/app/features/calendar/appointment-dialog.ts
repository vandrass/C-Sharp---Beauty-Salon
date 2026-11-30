import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogModule,
  MatDialogRef,
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Observable, firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { DurationPipe } from '../../shared/duration.pipe';
import { PhonePipe } from '../../shared/phone.pipe';
import { SALON_CURRENCY } from '../../shared/settings';
import { CalendarApi, StatusAction } from './calendar-api';
import { Appointment, STATUS_LABELS } from './calendar.models';
import { BookingDialog, BookingDialogData } from './booking-dialog';
import { asDate, hhmm, nowMinutes, today, toMinutes } from './time';

/** Details of one appointment and the actions its status allows. Closes with true if anything changed. */
@Component({
  selector: 'app-appointment-dialog',
  imports: [
    CurrencyPipe,
    DatePipe,
    DurationPipe,
    PhonePipe,
    FormsModule,
    MatDialogModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
  ],
  templateUrl: './appointment-dialog.html',
  styleUrl: './appointment-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppointmentDialog {
  private readonly api = inject(CalendarApi);
  private readonly dialog = inject(MatDialog);
  private readonly dialogRef = inject<MatDialogRef<AppointmentDialog, boolean>>(MatDialogRef);

  readonly appointment = signal(inject<Appointment>(MAT_DIALOG_DATA));
  readonly canManage = inject(AuthService).canManageSchedule;
  readonly currency = SALON_CURRENCY;
  readonly labels = STATUS_LABELS;
  readonly hhmm = hhmm;
  readonly asDate = asDate;

  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly cancelling = signal(false);
  cancelReason = '';
  private changed = false;

  readonly status = computed(() => this.appointment().status);
  readonly hasStarted = computed(() => {
    const a = this.appointment();
    return a.date < today() || (a.date === today() && toMinutes(a.start) <= nowMinutes());
  });

  act(action: StatusAction): void {
    void this.run(this.api.changeStatus(this.appointment().id, action));
  }

  confirmCancel(): void {
    void this.run(this.api.cancel(this.appointment().id, this.cancelReason.trim() || null)).then(
      () => this.cancelling.set(false),
    );
  }

  reschedule(): void {
    const a = this.appointment();
    this.dialog
      .open<BookingDialog, BookingDialogData, Appointment>(BookingDialog, {
        data: { date: a.date, appointment: a },
        width: '620px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((moved) => {
        if (moved) {
          this.appointment.set(moved);
          this.changed = true;
        }
      });
  }

  close(): void {
    this.dialogRef.close(this.changed);
  }

  private async run(request: Observable<Appointment>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      this.appointment.set(await firstValueFrom(request));
      this.changed = true;
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}
