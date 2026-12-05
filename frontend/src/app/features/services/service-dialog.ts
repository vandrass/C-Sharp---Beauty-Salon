import { TranslatePipe } from '../../core/i18n/i18n';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { SERVICE_RULES, SalonService, SaveServiceRequest } from './service.models';
import { ServicesApi } from './services-api';

export interface ServiceDialogData {
  service?: SalonService;
}

const multipleOf =
  (step: number): ValidatorFn =>
  (control) =>
    control.value == null || control.value % step === 0 ? null : { multipleOf: { step } };

const maxTwoDecimals: ValidatorFn = (control) =>
  control.value == null || Math.round(control.value * 100) === control.value * 100
    ? null
    : { decimals: true };

/** Create / edit a service. Closes with the saved service on success. */
@Component({
  selector: 'app-service-dialog',
  imports: [
    TranslatePipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
  ],
  templateUrl: './service-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ServiceDialog {
  private readonly api = inject(ServicesApi);
  private readonly dialogRef = inject<MatDialogRef<ServiceDialog, SalonService>>(MatDialogRef);
  private readonly data = inject<ServiceDialogData>(MAT_DIALOG_DATA);

  readonly rules = SERVICE_RULES;
  readonly isEdit = this.data.service !== undefined;
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).group({
    name: [
      this.data.service?.name ?? '',
      [Validators.required, Validators.maxLength(SERVICE_RULES.nameMaxLength)],
    ],
    description: [
      this.data.service?.description ?? '',
      Validators.maxLength(SERVICE_RULES.descriptionMaxLength),
    ],
    durationMinutes: [
      this.data.service?.durationMinutes ?? 30,
      [
        Validators.required,
        Validators.min(SERVICE_RULES.minDuration),
        Validators.max(SERVICE_RULES.maxDuration),
        multipleOf(SERVICE_RULES.durationStep),
      ],
    ],
    price: [
      this.data.service?.price ?? 0,
      [
        Validators.required,
        Validators.min(0),
        Validators.max(SERVICE_RULES.maxPrice),
        maxTwoDecimals,
      ],
    ],
  });

  async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    const request: SaveServiceRequest = {
      name: value.name!.trim(),
      description: value.description?.trim() || null,
      durationMinutes: Number(value.durationMinutes),
      price: Number(value.price),
    };

    this.saving.set(true);
    this.error.set(null);
    try {
      const existing = this.data.service;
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
