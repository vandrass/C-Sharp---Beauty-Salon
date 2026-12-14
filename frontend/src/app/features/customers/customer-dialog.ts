import { TranslatePipe } from '../../core/i18n/i18n';
import { LANGUAGES } from '../../core/i18n/languages';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { CUSTOMER_RULES, Customer, SaveCustomerRequest } from './customer.models';
import { CustomersApi } from './customers-api';

export interface CustomerDialogData {
  customer?: Customer;
  /** Use `customer` only to prefill the form; save as a new customer. */
  prefillOnly?: boolean;
}

/** Mirrors the domain rule: a customer needs a phone number or an email address. */
const phoneOrEmail: ValidatorFn = (group) => {
  const phone = (group.get('phone')?.value as string | null)?.trim();
  const email = (group.get('email')?.value as string | null)?.trim();
  return phone || email ? null : { contactRequired: true };
};

const PHONE_PATTERN = /^\+?[\d\s\-().]{7,25}$/;

@Component({
  selector: 'app-customer-dialog',
  imports: [
    TranslatePipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatCheckboxModule,
    MatSelectModule,
  ],
  templateUrl: './customer-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerDialog {
  private readonly api = inject(CustomersApi);
  private readonly dialogRef = inject<MatDialogRef<CustomerDialog, Customer>>(MatDialogRef);
  private readonly data = inject<CustomerDialogData>(MAT_DIALOG_DATA);

  readonly rules = CUSTOMER_RULES;
  readonly languages = LANGUAGES;
  readonly isEdit = this.data.customer !== undefined && !this.data.prefillOnly;
  readonly today = new Date().toISOString().slice(0, 10);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).group(
    {
      firstName: [
        this.data.customer?.firstName ?? '',
        [Validators.required, Validators.maxLength(CUSTOMER_RULES.nameMaxLength)],
      ],
      lastName: [
        this.data.customer?.lastName ?? '',
        [Validators.required, Validators.maxLength(CUSTOMER_RULES.nameMaxLength)],
      ],
      phone: [this.data.customer?.phone ?? '', Validators.pattern(PHONE_PATTERN)],
      email: [this.data.customer?.email ?? '', Validators.email],
      birthDate: [this.data.customer?.birthDate ?? ''],
      notes: [this.data.customer?.notes ?? '', Validators.maxLength(CUSTOMER_RULES.notesMaxLength)],
      marketingConsent: [this.data.customer?.marketingConsent ?? false],
      preferredLanguage: [this.data.customer?.preferredLanguage ?? ''],
    },
    { validators: phoneOrEmail },
  );

  async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const request: SaveCustomerRequest = {
      firstName: v.firstName!.trim(),
      lastName: v.lastName!.trim(),
      phone: v.phone?.trim() || null,
      email: v.email?.trim() || null,
      birthDate: v.birthDate || null,
      notes: v.notes?.trim() || null,
      marketingConsent: !!v.marketingConsent,
      preferredLanguage: v.preferredLanguage || null,
    };

    this.saving.set(true);
    this.error.set(null);
    try {
      const existing = this.isEdit ? this.data.customer : undefined;
      const saved = await firstValueFrom(
        existing
          ? this.api.update(existing.id, request, existing.version)
          : this.api.create(request),
      );
      this.dialogRef.close(saved);
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.saving.set(false);
    }
  }
}
