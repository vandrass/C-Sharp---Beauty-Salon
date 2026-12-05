import { TranslatePipe } from '../../core/i18n/i18n';
import { SalonSettings } from '../../core/salon-settings';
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
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { BillingApi } from '../billing/billing-api';
import { errorMessage } from '../../core/http/problem';
import { DurationPipe } from '../../shared/duration.pipe';
import { PhonePipe } from '../../shared/phone.pipe';
import { CalendarApi, StatusAction } from './calendar-api';
import { Appointment, STATUS_LABELS } from './calendar.models';
import { BookingDialog, BookingDialogData } from './booking-dialog';
import { asDate, hhmm, nowMinutes, today, toMinutes } from './time';

/** Details of one appointment and the actions its status allows. Closes with true if anything changed. */
@Component({
  selector: 'app-appointment-dialog',
  imports: [
    TranslatePipe,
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

  private readonly billing = inject(BillingApi);
  private readonly router = inject(Router);
  readonly appointment = signal(inject<Appointment>(MAT_DIALOG_DATA));
  readonly canBill = inject(AuthService).canBill;
  readonly canManage = inject(AuthService).canManageSchedule;
  readonly currency = inject(SalonSettings).currency;
  readonly labels = STATUS_LABELS;
  readonly hhmm = hhmm;
  readonly asDate = asDate;

  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly cancelling = signal(false);
  readonly declining = signal(false);
  cancelReason = '';
  declineReason = '';
  private changed = false;

  readonly status = computed(() => this.appointment().status);
  readonly hasStarted = computed(() => {
    const a = this.appointment();
    return a.date < today() || (a.date === today() && toMinutes(a.start) <= nowMinutes());
  });

  act(action: StatusAction): void {
    void this.run(this.api.changeStatus(this.appointment().id, action));
  }

  /** Online request: accept it (the customer is emailed). */
  confirmRequest(): void {
    void this.run(this.api.confirm(this.appointment().id));
  }

  declineRequest(): void {
    void this.run(this.api.decline(this.appointment().id, this.declineReason.trim() || null)).then(
      () => this.declining.set(false),
    );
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

  /** Draft invoice with every completed, not yet invoiced appointment of this customer on that day. */
  async createInvoice(): Promise<void> {
    const a = this.appointment();
    this.busy.set(true);
    this.error.set(null);
    try {
      const billable = await firstValueFrom(this.billing.billable(a.customerId, a.date));
      const ids = billable.some((b) => b.id === a.id) ? billable.map((b) => b.id) : [a.id];
      const invoice = await firstValueFrom(this.billing.create(ids));
      this.dialogRef.close(true);
      await this.router.navigate(['/billing', invoice.id]);
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  openInvoice(): void {
    this.dialogRef.close(this.changed);
    void this.router.navigate(['/billing', this.appointment().invoiceId]);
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
