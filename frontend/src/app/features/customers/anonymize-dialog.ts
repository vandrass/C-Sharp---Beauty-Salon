import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { errorMessage } from '../../core/http/problem';
import { Customer } from './customer.models';
import { CustomersApi } from './customers-api';

/** Confirms the irreversible "right to be forgotten" request. Closes with true when done. */
@Component({
  selector: 'app-anonymize-dialog',
  imports: [FormsModule, MatButtonModule, MatCheckboxModule, MatDialogModule, MatIconModule],
  template: `
    <h2 mat-dialog-title>Anonymize {{ customer.fullName }}?</h2>
    <mat-dialog-content>
      <p>
        This erases the customer's personal data on their request.
        <strong>It can't be undone.</strong>
      </p>
      <ul class="anon-list">
        <li>Name, phone, email, birthday, notes and marketing consent are removed.</li>
        <li>Appointment notes and queued emails to them are deleted.</li>
        <li>
          Visits and invoices stay for your records and revenue. Issued invoices keep the name, as
          tax law requires.
        </li>
      </ul>
      <p class="muted">Tip: download their data first if they asked for a copy.</p>
      <mat-checkbox [(ngModel)]="understood">I understand this can't be undone</mat-checkbox>
      @if (error(); as message) {
        <p class="form-error" role="alert">{{ message }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancel</button>
      <button
        mat-flat-button
        class="danger-button"
        (click)="confirm()"
        [disabled]="!understood || busy()"
      >
        <mat-icon>person_remove</mat-icon> Anonymize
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
        this.error.set(errorMessage(e, 'Could not anonymize the customer.'));
      },
    });
  }
}
