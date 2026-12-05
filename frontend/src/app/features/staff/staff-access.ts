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
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { StaffMember } from './staff.models';

interface StaffAccount {
  status: 'None' | 'Invited' | 'Active';
  email: string | null;
  role: StaffRole | null;
}

const ROLE_HELP: Record<StaffRole, string> = {
  Owner: translate('staffAccess.help.Owner'),
  Manager: translate('staffAccess.help.Manager'),
  Receptionist: translate('staffAccess.help.Receptionist'),
  Staff: translate('staffAccess.help.Staff'),
};

/** Who can sign in as this staff member: invite by email, see status, resend. */
@Component({
  selector: 'app-staff-access',
  imports: [
    TranslatePipe,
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
            <span>{{ 'staffAccess.active' | t: { email: a.email, role: roleName(a.role) } }}</span>
          }
          @case ('Invited') {
            <mat-icon class="pending">schedule_send</mat-icon>
            <span>{{ 'staffAccess.invited' | t: { email: a.email, role: roleName(a.role) } }}</span>
          }
          @default {
            <mat-icon>no_accounts</mat-icon>
            <span>{{ 'staffAccess.none' | t: { name: member().firstName } }}</span>
          }
        }
      </p>

      @if (a.status !== 'Active' && !readonly()) {
        <form [formGroup]="form" (ngSubmit)="invite()" class="invite" novalidate>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'common.email' | t }}</mat-label>
            <input matInput type="email" formControlName="email" required />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'staffAccess.role' | t }}</mat-label>
            <mat-select formControlName="role">
              @for (r of roles(); track r) {
                <mat-option [value]="r">{{ roleName(r) }}</mat-option>
              }
            </mat-select>
            <mat-hint>{{ help[form.controls.role.value] }}</mat-hint>
          </mat-form-field>
          <button mat-flat-button type="submit" [disabled]="busy()">
            <mat-icon>send</mat-icon>
            {{ (a.status === 'Invited' ? 'staffAccess.resend' : 'staffAccess.send') | t }}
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

  /** Role names in the user's language (the API sends the English role name). */
  roleName(role: string | null | undefined): string {
    return role ? translate(`roles.${role as StaffRole}`) : '';
  }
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
      this.snackBar.open(
        translate('staffAccess.sent', { email: this.form.controls.email.value }),
        undefined,
        {
          duration: 4000,
        },
      );
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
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
