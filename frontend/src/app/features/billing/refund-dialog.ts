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

/** Give money back. Defaults to the method of the last payment and the full refundable amount. */
@Component({
  selector: 'app-refund-dialog',
  imports: [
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
    <h2 mat-dialog-title>Refund</h2>
    <form [formGroup]="form" (ngSubmit)="save()" novalidate>
      <mat-dialog-content class="form-fields">
        <p class="muted">
          {{ invoice.number }} · paid {{ invoice.paidAmount | currency: invoice.currency }}, can
          refund
          <strong>{{ invoice.refundableAmount | currency: invoice.currency }}</strong>
        </p>
        <mat-button-toggle-group
          formControlName="method"
          aria-label="Refund method"
          class="methods"
        >
          @for (m of methods; track m.value) {
            <mat-button-toggle [value]="m.value"
              ><mat-icon>{{ m.icon }}</mat-icon> {{ m.label }}</mat-button-toggle
            >
          }
        </mat-button-toggle-group>
        <mat-form-field appearance="outline">
          <mat-label>Amount</mat-label>
          <input
            matInput
            type="number"
            step="0.01"
            min="0.01"
            [max]="invoice.refundableAmount"
            formControlName="amount"
            required
          />
          <span matTextSuffix>{{ invoice.currency }}</span>
          @if (form.controls.amount.hasError('max')) {
            <mat-error>More than was paid</mat-error>
          }
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>Reason</mat-label>
          <input
            matInput
            formControlName="reason"
            maxlength="200"
            required
            cdkFocusInitial
            placeholder="Shown on the receipt"
          />
          @if (form.controls.reason.invalid) {
            <mat-error>A reason is required</mat-error>
          }
        </mat-form-field>
        @if (error(); as message) {
          <p class="form-error" role="alert">{{ message }}</p>
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Cancel</button>
        <button mat-flat-button type="submit" class="danger" [disabled]="saving()">
          Refund {{ form.controls.amount.value | currency: invoice.currency }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    .methods {
      flex-wrap: wrap;
      margin-bottom: 16px;
    }
    .danger {
      background: var(--mat-sys-error);
      color: var(--mat-sys-on-error);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RefundDialog {
  private readonly api = inject(BillingApi);
  private readonly dialogRef = inject<MatDialogRef<RefundDialog, Invoice>>(MatDialogRef);
  readonly invoice = inject<Invoice>(MAT_DIALOG_DATA);
  readonly methods = PAYMENT_METHODS;
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    method: [(this.invoice.payments.at(-1)?.method ?? 'Cash') as PaymentMethod],
    amount: [
      this.invoice.refundableAmount,
      [Validators.required, Validators.min(0.01), Validators.max(this.invoice.refundableAmount)],
    ],
    reason: ['', [Validators.required, Validators.maxLength(200)]],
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
          this.api.refund(this.invoice.id, v.method, Number(v.amount), v.reason.trim()),
        ),
      );
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.saving.set(false);
    }
  }
}
