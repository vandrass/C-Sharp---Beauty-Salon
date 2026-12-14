import { MissingPartsPipe } from '../auth/missing-parts.pipe';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { I18n, TranslatePipe, translate } from '../../core/i18n/i18n';
import { PASSWORD_MIN_LENGTH, passwordValidators } from '../auth/password-rules';

/** Client portal sign-up (E8-2). The answer never says whether the email already has an account (ADR 0011). */
@Component({
  selector: 'app-sign-up-page',
  imports: [
    TranslatePipe,
    MissingPartsPipe,
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatCheckboxModule,
    MatIconModule,
  ],
  template: `
    <div class="login">
      <mat-card appearance="outlined" class="login__card">
        <mat-card-header>
          <mat-icon mat-card-avatar class="login__logo" aria-hidden="true">spa</mat-icon>
          <mat-card-title>{{ 'portal.signUp.title' | t }}</mat-card-title>
          <mat-card-subtitle>{{ 'portal.signUp.subtitle' | t }}</mat-card-subtitle>
        </mat-card-header>
        @if (sent()) {
          <mat-card-content class="login__fields">
            <p role="status">
              <mat-icon inline>mark_email_unread</mat-icon>
              {{ 'portal.signUp.sent' | t: { email: form.controls.email.value } }}
            </p>
          </mat-card-content>
          <mat-card-actions
            ><a mat-button routerLink="/book">{{
              'portal.signUp.backToBooking' | t
            }}</a></mat-card-actions
          >
        } @else {
          <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-card-content class="login__fields">
              <div class="name-row">
                <mat-form-field appearance="outline">
                  <mat-label>{{ 'common.firstName' | t }}</mat-label>
                  <input matInput formControlName="firstName" autocomplete="given-name" required />
                </mat-form-field>
                <mat-form-field appearance="outline">
                  <mat-label>{{ 'common.lastName' | t }}</mat-label>
                  <input matInput formControlName="lastName" autocomplete="family-name" required />
                </mat-form-field>
              </div>
              <mat-form-field appearance="outline">
                <mat-label>{{ 'common.email' | t }}</mat-label>
                <input
                  matInput
                  type="email"
                  formControlName="email"
                  autocomplete="email"
                  required
                />
                @if (form.controls.email.invalid) {
                  <mat-error>{{ 'auth.emailInvalid' | t }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>{{ 'portal.signUp.phoneOptional' | t }}</mat-label>
                <input matInput type="tel" formControlName="phone" autocomplete="tel" />
                <mat-hint>{{ 'portal.signUp.phoneHint' | t }}</mat-hint>
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>{{ 'common.password' | t }}</mat-label>
                <input
                  matInput
                  type="password"
                  formControlName="password"
                  autocomplete="new-password"
                  required
                />
                @if (
                  form.controls.password.hasError('minlength') ||
                  form.controls.password.hasError('required')
                ) {
                  <mat-error>{{ 'password.tooShort' | t: { min: minLength } }}</mat-error>
                } @else if (form.controls.password.getError('strength'); as s) {
                  <mat-error>{{ s.missing | missingParts }}</mat-error>
                }
              </mat-form-field>
              <mat-checkbox formControlName="marketingConsent">
                {{ 'portal.signUp.marketing' | t }}
              </mat-checkbox>
              @if (error(); as message) {
                <p class="login__error" role="alert">{{ message }}</p>
              }
            </mat-card-content>
            <mat-card-actions class="actions-row">
              <a mat-button routerLink="/login">{{ 'portal.signUp.haveAccount' | t }}</a>
              <button mat-flat-button type="submit" [disabled]="busy()">
                {{ 'portal.signUp.create' | t }}
              </button>
            </mat-card-actions>
          </form>
        }
      </mat-card>
    </div>
  `,
  styleUrl: '../auth/login-page.scss',
  styles: `
    .name-row {
      display: flex;
      flex-direction: row;
      gap: 12px;
    }
    .name-row mat-form-field {
      flex: 1 1 0;
      min-width: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignUpPage {
  private readonly http = inject(HttpClient);
  private readonly lang = inject(I18n).lang;
  readonly minLength = PASSWORD_MIN_LENGTH;
  readonly form = inject(FormBuilder).nonNullable.group({
    firstName: ['', [Validators.required, Validators.maxLength(50)]],
    lastName: ['', [Validators.required, Validators.maxLength(50)]],
    email: ['', [Validators.required, Validators.email]],
    phone: [''],
    password: ['', passwordValidators],
    marketingConsent: [false],
  });
  readonly sent = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  async submit(): Promise<void> {
    if (this.form.invalid || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const v = this.form.getRawValue();
      await firstValueFrom(
        this.http.post('/api/portal/sign-up', {
          ...v,
          phone: v.phone.trim() || null,
          language: this.lang,
        }),
      );
      this.sent.set(true);
    } catch (e) {
      this.error.set(errorMessage(e, translate('portal.signUp.failed')));
    } finally {
      this.busy.set(false);
    }
  }
}
