import { MissingPartsPipe } from './missing-parts.pipe';
import { TranslatePipe } from '../../core/i18n/i18n';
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
    TranslatePipe,
    MissingPartsPipe,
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
            (isInvite() ? 'auth.welcomeTeam' : 'auth.chooseNewPassword') | t
          }}</mat-card-title>
          <mat-card-subtitle>{{ email() }}</mat-card-subtitle>
        </mat-card-header>
        @if (done()) {
          <mat-card-content class="login__fields">
            <p role="status">{{ 'auth.passwordChangedSignIn' | t }}</p>
          </mat-card-content>
          <mat-card-actions
            ><a mat-flat-button routerLink="/login">{{ 'auth.signIn' | t }}</a></mat-card-actions
          >
        } @else if (!email() || !token()) {
          <mat-card-content class="login__fields">
            <p class="login__error" role="alert">{{ 'auth.linkIncomplete' | t }}</p>
          </mat-card-content>
        } @else {
          <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-card-content class="login__fields">
              @if (isInvite()) {
                <p>{{ 'auth.setPasswordToActivate' | t }}</p>
              }
              <mat-form-field appearance="outline">
                <mat-label>{{ 'account.newPassword' | t }}</mat-label>
                <input
                  matInput
                  type="password"
                  formControlName="password"
                  autocomplete="new-password"
                  required
                />
                <mat-hint>{{ 'password.hint' | t: { min: minLength } }}</mat-hint>
                @if (form.controls.password.hasError('minlength')) {
                  <mat-error>{{ 'password.tooShort' | t: { min: minLength } }}</mat-error>
                } @else if (form.controls.password.getError('strength'); as s) {
                  <mat-error>{{ s.missing | missingParts }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>{{ 'password.repeat' | t }}</mat-label>
                <input
                  matInput
                  type="password"
                  formControlName="confirm"
                  autocomplete="new-password"
                  required
                />
              </mat-form-field>
              @if (form.hasError('mismatch') && form.controls.confirm.touched) {
                <p class="login__error">{{ 'password.mismatch' | t }}</p>
              }
              @if (error(); as message) {
                <p class="login__error" role="alert">{{ message }}</p>
              }
            </mat-card-content>
            <mat-card-actions>
              <button mat-flat-button type="submit" class="login__submit" [disabled]="busy()">
                {{ (isInvite() ? 'auth.activateAccount' : 'auth.changePassword') | t }}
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
