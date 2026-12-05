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
import { I18n, Key, TranslatePipe } from '../../core/i18n/i18n';
import { PortalApi } from './portal-api';
import { MyAppointment, MyAppointments } from './portal.models';

/** The customer's upcoming and past appointments, with cancel inside the salon's window (E8-5). */
@Component({
  selector: 'app-my-appointments-page',
  imports: [
    TranslatePipe,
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
  private readonly i18n = inject(I18n);

  /** Set after booking, to highlight the new appointment. */
  readonly booked = input<string>();

  readonly asDate = asDate;
  readonly hhmm = hhmm;
  /** Statuses are worded for customers ("Missed", "Waiting for confirmation"), not as the back office names them. */
  statusKey(status: string): Key {
    return `portal.my.status.${status}` as Key;
  }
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
      this.error.set(errorMessage(e, this.i18n.t('portal.my.couldNotLoad')));
    }
  }

  async cancel(a: MyAppointment): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.cancel(a.id));
      this.snackBar.open(
        this.i18n.t('portal.my.cancelled', { service: a.serviceName }),
        undefined,
        { duration: 3000 },
      );
      this.confirmingCancel.set(null);
      await this.load();
    } catch (e) {
      this.snackBar.open(
        errorMessage(e, this.i18n.t('portal.my.couldNotCancel')),
        this.i18n.t('common.ok'),
        { duration: 6000 },
      );
    } finally {
      this.busy.set(false);
    }
  }
}
