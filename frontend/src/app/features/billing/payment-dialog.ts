import { TranslatePipe } from '../../core/i18n/i18n';
import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { BillingApi } from './billing-api';
import { Invoice, PAYMENT_METHODS, PaymentMethod } from './billing.models';

/** Record a (partial) payment. Defaults to the full balance. */
@Component({
  selector: 'app-payment-dialog',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MatIconModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ 'billing.invoice.recordPayment' | t }}</h2>
    <form [formGroup]="form" (ngSubmit)="save()" novalidate>
      <mat-dialog-content class="form-fields">
        <p class="muted">
          {{ 'billing.pay.balance' | t: { number: invoice.number } }}
          <strong>{{ invoice.balance | currency: invoice.currency }}</strong>
        </p>
        <mat-button-toggle-group
          formControlName="method"
          [attr.aria-label]="'billing.pay.method' | t"
          class="methods"
        >
          @for (m of methods; track m.value) {
            <mat-button-toggle [value]="m.value"
              ><mat-icon>{{ m.icon }}</mat-icon> {{ m.label }}</mat-button-toggle
            >
          }
        </mat-button-toggle-group>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'billing.invoice.amount' | t }}</mat-label>
          <input
            matInput
            type="number"
            step="0.01"
            min="0.01"
            [max]="invoice.balance"
            formControlName="amount"
            required
            cdkFocusInitial
          />
          <span matTextSuffix>{{ invoice.currency }}</span>
          @if (form.controls.amount.hasError('max')) {
            <mat-error>{{ 'billing.pay.moreThanBalance' | t }}</mat-error>
          } @else if (form.controls.amount.invalid) {
            <mat-error>{{ 'billing.pay.aboveZero' | t }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'billing.pay.reference' | t }}</mat-label>
          <input
            matInput
            formControlName="reference"
            maxlength="100"
            [placeholder]="'billing.pay.referencePlaceholder' | t"
          />
        </mat-form-field>
        @if (error(); as message) {
          <p class="form-error" role="alert">{{ message }}</p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
        <button mat-flat-button type="submit" [disabled]="saving()">
          {{
            'billing.pay.record'
              | t: { amount: form.controls.amount.value | currency: invoice.currency }
          }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .methods {
      flex-wrap: wrap;
      margin-bottom: 16px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentDialog {
  private readonly api = inject(BillingApi);
  private readonly dialogRef = inject<MatDialogRef<PaymentDialog, Invoice>>(MatDialogRef);
  readonly invoice = inject<Invoice>(MAT_DIALOG_DATA);
  readonly methods = PAYMENT_METHODS;
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    method: ['Cash' as PaymentMethod],
    amount: [
      this.invoice.balance,
      [Validators.required, Validators.min(0.01), Validators.max(this.invoice.balance)],
    ],
    reference: [''],
  });

  async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.saving.set(true);
    this.error.set(null);
    try {
      this.dialogRef.close(
        await firstValueFrom(
          this.api.pay(this.invoice.id, v.method, Number(v.amount), v.reference.trim() || null),
        ),
      );
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.saving.set(false);
    }
  }
}
