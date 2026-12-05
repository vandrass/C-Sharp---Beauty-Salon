import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { asDate, hhmm } from '../calendar/time';
import { PortalApi } from './portal-api';
import { MyAppointment, MyAppointments } from './portal.models';

const STATUS_TEXT: Record<string, string> = {
  Booked: 'Booked',
  Requested: 'Waiting for confirmation',
  CheckedIn: 'Checked in',
  Completed: 'Done',
  Cancelled: 'Cancelled',
  NoShow: 'Missed',
};

/** The customer's upcoming and past appointments, with cancel inside the salon's window (E8-5). */
@Component({
  selector: 'app-my-appointments-page',
  imports: [
    CurrencyPipe,
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './my-appointments-page.html',
  styleUrl: './my-appointments-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyAppointmentsPage {
  private readonly api = inject(PortalApi);
  private readonly snackBar = inject(MatSnackBar);

  /** Set after booking, to highlight the new appointment. */
  readonly booked = input<string>();

  readonly asDate = asDate;
  readonly hhmm = hhmm;
  readonly statusText = STATUS_TEXT;
  readonly data = signal<MyAppointments | null>(null);
  readonly error = signal<string | null>(null);
  readonly confirmingCancel = signal<string | null>(null);
  readonly busy = signal(false);

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.mine()));
    } catch (e) {
      this.error.set(errorMessage(e, 'Could not load your appointments.'));
    }
  }

  async cancel(a: MyAppointment): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.cancel(a.id));
      this.snackBar.open(`Cancelled ${a.serviceName}`, undefined, { duration: 3000 });
      this.confirmingCancel.set(null);
      await this.load();
    } catch (e) {
      this.snackBar.open(errorMessage(e, 'Could not cancel.'), 'OK', { duration: 6000 });
    } finally {
      this.busy.set(false);
    }
  }
}
