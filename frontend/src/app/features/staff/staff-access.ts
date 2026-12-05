import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { StaffRole } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { StaffMember } from './staff.models';

interface StaffAccount {
  status: 'None' | 'Invited' | 'Active';
  email: string | null;
  role: StaffRole | null;
}

const ROLE_HELP: Record<StaffRole, string> = {
  Owner: 'Everything, including settings, refunds and inviting managers',
  Manager: 'Everything except inviting owners or managers',
  Receptionist: 'Calendar, customers and billing; no staff or settings changes',
  Staff: 'Their own day on the phone (My day): check in and complete their appointments',
};

/** Who can sign in as this staff member: invite by email, see status, resend. */
@Component({
  selector: 'app-staff-access',
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule,
  ],
  template: `
    @if (account(); as a) {
      <p class="status">
        @switch (a.status) {
          @case ('Active') {
            <mat-icon class="ok">verified_user</mat-icon>
            <span
              ><strong>{{ a.email }}</strong> can sign in as <strong>{{ a.role }}</strong>.</span
            >
          }
          @case ('Invited') {
            <mat-icon class="pending">schedule_send</mat-icon>
            <span
              >Invitation sent to <strong>{{ a.email }}</strong> ({{ a.role }}). Waiting for them to
              set a password.</span
            >
          }
          @default {
            <mat-icon>no_accounts</mat-icon>
            <span
              >No login yet. Invite {{ member().firstName }} to give them access to the back
              office.</span
            >
          }
        }
      </p>

      @if (a.status !== 'Active' && !readonly()) {
        <form [formGroup]="form" (ngSubmit)="invite()" class="invite" novalidate>
          <mat-form-field appearance="outline">
            <mat-label>Email</mat-label>
            <input matInput type="email" formControlName="email" required />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Role</mat-label>
            <mat-select formControlName="role">
              @for (r of roles(); track r) {
                <mat-option [value]="r">{{ r }}</mat-option>
              }
            </mat-select>
            <mat-hint>{{ help[form.controls.role.value] }}</mat-hint>
          </mat-form-field>
          <button mat-flat-button type="submit" [disabled]="busy()">
            <mat-icon>send</mat-icon>
            {{ a.status === 'Invited' ? 'Resend invitation' : 'Send invitation' }}
          </button>
        </form>
      }
    }
  `,
  styles: `
    .status {
      display: flex;
      align-items: flex-start;
      gap: 10px;
      margin: 8px 0 16px;
    }
    .ok {
      color: var(--salon-success);
    }
    .pending {
      color: var(--mat-sys-tertiary);
    }
    .invite {
      display: grid;
      grid-template-columns: minmax(0, 2fr) minmax(0, 1fr) auto;
      gap: 12px;
      align-items: start;
      @media (max-width: 699px) {
        grid-template-columns: 1fr;
      }
      button {
        margin-top: 8px;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StaffAccess {
  private readonly http = inject(HttpClient);
  private readonly snackBar = inject(MatSnackBar);
  private readonly auth = inject(AuthService);

  readonly member = input.required<StaffMember>();
  readonly readonly = input(false);

  readonly help = ROLE_HELP;
  readonly account = signal<StaffAccount | null>(null);
  readonly busy = signal(false);
  /** Only owners may grant owner or manager rights (enforced by the API too). */
  readonly roles = computed<StaffRole[]>(() =>
    this.auth.isOwner() ? ['Receptionist', 'Staff', 'Manager', 'Owner'] : ['Receptionist', 'Staff'],
  );

  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    role: ['Receptionist' as StaffRole],
  });

  constructor() {
    effect(() => {
      const m = this.member();
      void this.load(m.id, m.email);
    });
  }

  async invite(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    try {
      this.account.set(
        await firstValueFrom(
          this.http.post<StaffAccount>(
            `/api/v1/staff/${this.member().id}/account/invite`,
            this.form.getRawValue(),
          ),
        ),
      );
      this.snackBar.open(`Invitation sent to ${this.form.controls.email.value}`, undefined, {
        duration: 4000,
      });
    } catch (e) {
      this.snackBar.open(errorMessage(e), 'Close');
    } finally {
      this.busy.set(false);
    }
  }

  private async load(staffId: string, defaultEmail: string | null): Promise<void> {
    try {
      const account = await firstValueFrom(
        this.http.get<StaffAccount>(`/api/v1/staff/${staffId}/account`),
      );
      this.account.set(account);
      this.form.patchValue({
        email: account.email ?? defaultEmail ?? '',
        role: account.role ?? 'Receptionist',
      });
    } catch {
      this.account.set(null); // not allowed (e.g. receptionist): the tab stays empty
    }
  }
}
