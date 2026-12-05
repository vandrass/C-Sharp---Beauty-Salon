import { TranslatePipe } from '../../core/i18n/i18n';
import { SalonSettings } from '../../core/salon-settings';
import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import {
  MAT_DIALOG_DATA,
  MatDialog,
  MatDialogModule,
  MatDialogRef,
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import {
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  firstValueFrom,
  map,
  of,
  startWith,
  switchMap,
  tap,
} from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { DurationPipe } from '../../shared/duration.pipe';
import { PhonePipe } from '../../shared/phone.pipe';
import { CustomerDialog, CustomerDialogData } from '../customers/customer-dialog';
import { Customer } from '../customers/customer.models';
import { CustomersApi } from '../customers/customers-api';
import { SalonService } from '../services/service.models';
import { ServicesApi } from '../services/services-api';
import { CalendarApi } from './calendar-api';
import { Appointment, StaffSlots } from './calendar.models';
import { hhmm } from './time';

export interface BookingDialogData {
  date: string;
  /** Pre-selected from a click in the calendar. */
  staffMemberId?: string;
  time?: string; // "HH:mm"
  /** Reschedule this appointment instead of booking a new one. */
  appointment?: Appointment;
}

interface Selection {
  staffMemberId: string;
  time: string; // "HH:mm:ss"
}

/** Book a new appointment, or move an existing one, by picking from free slots. */
@Component({
  selector: 'app-booking-dialog',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    DurationPipe,
    PhonePipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatAutocompleteModule,
    MatChipsModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './booking-dialog.html',
  styleUrl: './booking-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookingDialog {
  private readonly api = inject(CalendarApi);
  private readonly customersApi = inject(CustomersApi);
  private readonly dialog = inject(MatDialog);
  private readonly dialogRef = inject<MatDialogRef<BookingDialog, Appointment>>(MatDialogRef);
  readonly data = inject<BookingDialogData>(MAT_DIALOG_DATA);

  readonly currency = inject(SalonSettings).currency;
  readonly hhmm = hhmm;
  readonly moving = this.data.appointment;
  readonly services = toSignal(inject(ServicesApi).list(), { initialValue: [] as SalonService[] });

  readonly form = inject(FormBuilder).group({
    customer: [null as Customer | string | null, Validators.required],
    serviceId: [this.moving?.serviceId ?? '', Validators.required],
    date: [this.moving?.date ?? this.data.date, Validators.required],
    staffMemberId: [this.moving?.staffMemberId ?? this.data.staffMemberId ?? ''],
    notes: [''],
  });

  readonly selection = signal<Selection | null>(null);
  readonly loadingSlots = signal(false);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  /** Shown when the clicked time is not free. */
  readonly requestedTimeUnavailable = signal(false);
  private requestedTime = this.data.time ?? (this.moving ? hhmm(this.moving.start) : undefined);

  private readonly value = toSignal(
    this.form.valueChanges.pipe(startWith(this.form.getRawValue())),
    {
      initialValue: this.form.getRawValue(),
    },
  );
  readonly selectedService = computed(() =>
    this.services().find((s) => s.id === this.value().serviceId),
  );
  readonly customer = computed(() => {
    const c = this.value().customer;
    return typeof c === 'object' ? c : null;
  });

  /** Customer search as you type. */
  readonly customerOptions = toSignal(
    this.form.controls.customer.valueChanges.pipe(
      debounceTime(200),
      map((v) => (typeof v === 'string' ? v.trim() : '')),
      distinctUntilChanged(),
      switchMap((search) =>
        search.length < 2
          ? of([] as Customer[])
          : this.customersApi.list({ search, pageSize: 8 }).pipe(
              map((page) => page.items),
              catchError(() => of([] as Customer[])),
            ),
      ),
    ),
    { initialValue: [] as Customer[] },
  );

  /** Free slots for every qualified staff member; refreshed when service, date or customer change. */
  readonly availability = toSignal(
    combineLatest([
      toObservable(computed(() => this.value().serviceId)),
      toObservable(computed(() => this.value().date)),
      toObservable(computed(() => this.customer()?.id ?? this.moving?.customerId ?? null)),
    ]).pipe(
      debounceTime(0),
      tap(() => {
        this.loadingSlots.set(true);
        this.selection.set(null);
      }),
      switchMap(([serviceId, date, customerId]) =>
        !serviceId || !date
          ? of([] as StaffSlots[])
          : this.api
              .availability({ serviceId, date, customerId, excludeAppointmentId: this.moving?.id })
              .pipe(catchError(() => of([] as StaffSlots[]))),
      ),
      tap((slots) => {
        this.loadingSlots.set(false);
        this.preselect(slots);
      }),
    ),
    { initialValue: [] as StaffSlots[] },
  );

  /** Slots grouped per staff member, filtered by the staff choice ("" = anyone qualified). */
  readonly visibleSlots = computed(() => {
    const staffId = this.value().staffMemberId;
    return this.availability().filter((s) => !staffId || s.staffMemberId === staffId);
  });
  readonly noSlots = computed(
    () =>
      !this.loadingSlots() &&
      !!this.value().serviceId &&
      this.visibleSlots().every((s) => s.slots.length === 0),
  );

  readonly displayCustomer = (c: Customer | string | null): string =>
    c && typeof c === 'object' ? c.fullName : (c ?? '');

  constructor() {
    if (this.moving) {
      this.form.controls.customer.setValue({
        id: this.moving.customerId,
        fullName: this.moving.customerName,
        phone: this.moving.customerPhone,
      } as Customer);
      this.form.controls.customer.disable();
      this.form.controls.serviceId.disable();
    }
  }

  select(staffMemberId: string, time: string): void {
    this.selection.set({ staffMemberId, time });
    this.requestedTimeUnavailable.set(false);
  }

  isSelected(staffMemberId: string, time: string): boolean {
    const s = this.selection();
    return s?.staffMemberId === staffMemberId && s.time === time;
  }

  newCustomer(): void {
    const typed = this.form.controls.customer.value;
    const [firstName, ...rest] = typeof typed === 'string' ? typed.trim().split(/\s+/) : [''];
    this.dialog
      .open<CustomerDialog, CustomerDialogData, Customer>(CustomerDialog, {
        data: {
          customer: firstName
            ? ({ firstName, lastName: rest.join(' ') } as unknown as Customer)
            : undefined,
          prefillOnly: true,
        },
        width: '560px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((created) => created && this.form.controls.customer.setValue(created));
  }

  async save(): Promise<void> {
    const selection = this.selection();
    const customer = this.moving ? null : this.customer();
    if (!selection || (!this.moving && !customer) || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.saving.set(true);
    this.error.set(null);
    try {
      const saved = await firstValueFrom(
        this.moving
          ? this.api.reschedule(
              this.moving.id,
              { staffMemberId: selection.staffMemberId, date: v.date!, startTime: selection.time },
              this.moving.version,
            )
          : this.api.book({
              customerId: customer!.id,
              serviceId: v.serviceId!,
              staffMemberId: selection.staffMemberId,
              date: v.date!,
              startTime: selection.time,
              notes: v.notes?.trim() || null,
            }),
      );
      this.dialogRef.close(saved);
    } catch (e) {
      this.error.set(errorMessage(e));
      // The slot may have just been taken by someone else: refresh the list.
      this.form.controls.date.setValue(this.form.controls.date.value);
    } finally {
      this.saving.set(false);
    }
  }

  /** After the first load, select the time that was clicked in the calendar if it is free. */
  private preselect(slots: StaffSlots[]): void {
    if (!this.requestedTime) {
      return;
    }
    const wanted = `${this.requestedTime}:00`;
    const staffId = this.form.controls.staffMemberId.value;
    const match = slots.find(
      (s) => (!staffId || s.staffMemberId === staffId) && s.slots.includes(wanted),
    );
    if (match) {
      this.select(match.staffMemberId, wanted);
    } else if (this.value().serviceId) {
      this.requestedTimeUnavailable.set(true);
    }
    if (this.value().serviceId) {
      this.requestedTime = undefined;
    }
  }
}
