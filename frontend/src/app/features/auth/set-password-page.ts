import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { SalonSettings } from '../../core/salon-settings';
import { PASSWORD_MIN_LENGTH, passwordValidators, sameAs } from './password-rules';

/**
 * Two flows, one page (route data `mode`):
 * - "reset": /reset-password?email=&token= from the forgot-password email
 * - "invite": /accept-invite?email=&token= from a staff invitation (sets the first password and signs in)
 */
@Component({
  selector: 'app-set-password-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
  ],
  template: `
    <div class="login">
      <mat-card appearance="outlined" class="login__card">
        <mat-card-header>
          <mat-icon mat-card-avatar class="login__logo" aria-hidden="true">{{
            isInvite() ? 'waving_hand' : 'key'
          }}</mat-icon>
          <mat-card-title>{{
            isInvite() ? 'Welcome to the team' : 'Choose a new password'
          }}</mat-card-title>
          <mat-card-subtitle>{{ email() }}</mat-card-subtitle>
        </mat-card-header>
        @if (done()) {
          <mat-card-content class="login__fields">
            <p role="status">Your password was changed. Sign in with the new one.</p>
          </mat-card-content>
          <mat-card-actions><a mat-flat-button routerLink="/login">Sign in</a></mat-card-actions>
        } @else if (!email() || !token()) {
          <mat-card-content class="login__fields">
            <p class="login__error" role="alert">
              This link is incomplete. Open it again from the email.
            </p>
          </mat-card-content>
        } @else {
          <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-card-content class="login__fields">
              @if (isInvite()) {
                <p>Set a password to activate your account.</p>
              }
              <mat-form-field appearance="outline">
                <mat-label>New password</mat-label>
                <input
                  matInput
                  type="password"
                  formControlName="password"
                  autocomplete="new-password"
                  required
                />
                <mat-hint
                  >At least {{ minLength }} characters, upper and lower case and a digit</mat-hint
                >
                @if (form.controls.password.hasError('minlength')) {
                  <mat-error>At least {{ minLength }} characters</mat-error>
                } @else if (form.controls.password.getError('strength'); as s) {
                  <mat-error>Add {{ s.missing.join(', ') }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Repeat password</mat-label>
                <input
                  matInput
                  type="password"
                  formControlName="confirm"
                  autocomplete="new-password"
                  required
                />
              </mat-form-field>
              @if (form.hasError('mismatch') && form.controls.confirm.touched) {
                <p class="login__error">The passwords don't match.</p>
              }
              @if (error(); as message) {
                <p class="login__error" role="alert">{{ message }}</p>
              }
            </mat-card-content>
            <mat-card-actions>
              <button mat-flat-button type="submit" class="login__submit" [disabled]="busy()">
                {{ isInvite() ? 'Activate account' : 'Change password' }}
              </button>
            </mat-card-actions>
          </form>
        }
      </mat-card>
    </div>
  `,
  styleUrl: './login-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetPasswordPage {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly salon = inject(SalonSettings);
  private readonly router = inject(Router);

  readonly email = input<string>();
  readonly token = input<string>();
  readonly isInvite = computed(() => this.mode === 'invite');
  private readonly mode = inject(ActivatedRoute).snapshot.data['mode'] as 'reset' | 'invite';

  readonly minLength = PASSWORD_MIN_LENGTH;
  readonly done = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group(
    { password: ['', passwordValidators], confirm: [''] },
    { validators: sameAs('password', 'confirm') },
  );

  async submit(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    const password = this.form.controls.password.value;
    this.busy.set(true);
    this.error.set(null);
    try {
      if (this.isInvite()) {
        await this.auth.acceptInvitation(this.email()!, this.token()!, password);
        void this.salon.load();
        await this.router.navigateByUrl('/');
      } else {
        await firstValueFrom(
          this.http.post('/api/auth/reset-password', {
            email: this.email(),
            token: this.token(),
            newPassword: password,
          }),
        );
        this.done.set(true);
      }
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}
