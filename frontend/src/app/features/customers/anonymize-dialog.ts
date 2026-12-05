import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { Customer } from './customer.models';
import { CustomersApi } from './customers-api';

/** Confirms the irreversible "right to be forgotten" request. Closes with true when done. */
@Component({
  selector: 'app-anonymize-dialog',
  imports: [
    TranslatePipe,
    FormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatIconModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ 'customers.anonymize.title' | t: { name: customer.fullName } }}</h2>
    <mat-dialog-content>
      <p>
        {{ 'customers.anonymize.intro' | t }}
        <strong>{{ 'customers.anonymize.final' | t }}</strong>
      </p>
      <ul class="anon-list">
        <li>{{ 'customers.anonymize.removed' | t }}</li>
        <li>{{ 'customers.anonymize.deleted' | t }}</li>
        <li>{{ 'customers.anonymize.kept' | t }}</li>
      </ul>
      <p class="muted">{{ 'customers.anonymize.tip' | t }}</p>
      <mat-checkbox [(ngModel)]="understood">{{
        'customers.anonymize.understood' | t
      }}</mat-checkbox>
      @if (error(); as message) {
        <p class="form-error" role="alert">{{ message }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button
        mat-flat-button
        class="danger-button"
        (click)="confirm()"
        [disabled]="!understood || busy()"
      >
        <mat-icon>person_remove</mat-icon> {{ 'customers.anonymize.confirm' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .anon-list {
      padding-inline-start: 20px;
      margin: 8px 0 12px;
    }
    .anon-list li {
      margin-bottom: 4px;
    }
    .danger-button:not([disabled]) {
      --mat-button-filled-container-color: var(--mat-sys-error);
      --mat-button-filled-label-text-color: var(--mat-sys-on-error);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AnonymizeDialog {
  private readonly api = inject(CustomersApi);
  private readonly ref = inject(MatDialogRef<AnonymizeDialog, boolean>);
  readonly customer = inject<Customer>(MAT_DIALOG_DATA);

  understood = false;
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  confirm(): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.anonymize(this.customer.id).subscribe({
      next: () => this.ref.close(true),
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e, translate('customers.anonymize.failed')));
      },
    });
  }
}
