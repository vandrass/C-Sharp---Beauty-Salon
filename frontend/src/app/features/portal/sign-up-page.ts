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
import { PASSWORD_MIN_LENGTH, passwordValidators } from '../auth/password-rules';

/** Client portal sign-up (E8-2). The answer never says whether the email already has an account (ADR 0011). */
@Component({
  selector: 'app-sign-up-page',
  imports: [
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
          <mat-card-title>Create your account</mat-card-title>
          <mat-card-subtitle>Book online and see your appointments</mat-card-subtitle>
        </mat-card-header>
        @if (sent()) {
          <mat-card-content class="login__fields">
            <p role="status">
              <mat-icon inline>mark_email_unread</mat-icon>
              Almost done! We sent a link to <strong>{{ form.controls.email.value }}</strong>. Open
              it to confirm your email and sign in. It works for 3 days.
            </p>
          </mat-card-content>
          <mat-card-actions><a mat-button routerLink="/book">Back to booking</a></mat-card-actions>
        } @else {
          <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-card-content class="login__fields">
              <div class="name-row">
                <mat-form-field appearance="outline">
                  <mat-label>First name</mat-label>
                  <input matInput formControlName="firstName" autocomplete="given-name" required />
                </mat-form-field>
                <mat-form-field appearance="outline">
                  <mat-label>Last name</mat-label>
                  <input matInput formControlName="lastName" autocomplete="family-name" required />
                </mat-form-field>
              </div>
              <mat-form-field appearance="outline">
                <mat-label>Email</mat-label>
                <input
                  matInput
                  type="email"
                  formControlName="email"
                  autocomplete="email"
                  required
                />
                @if (form.controls.email.invalid) {
                  <mat-error>Enter a valid email</mat-error>
                }
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Phone (optional)</mat-label>
                <input matInput type="tel" formControlName="phone" autocomplete="tel" />
                <mat-hint>So the salon can reach you about your appointment</mat-hint>
              </mat-form-field>
              <mat-form-field appearance="outline">
                <mat-label>Password</mat-label>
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
                  <mat-error>At least {{ minLength }} characters</mat-error>
                } @else if (form.controls.password.getError('strength'); as s) {
                  <mat-error>Add {{ s.missing.join(', ') }}</mat-error>
                }
              </mat-form-field>
              <mat-checkbox formControlName="marketingConsent">
                Send me news and offers by email (you can change this any time)
              </mat-checkbox>
              @if (error(); as message) {
                <p class="login__error" role="alert">{{ message }}</p>
              }
            </mat-card-content>
            <mat-card-actions class="actions-row">
              <a mat-button routerLink="/login">I have an account</a>
              <button mat-flat-button type="submit" [disabled]="busy()">Create account</button>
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
        this.http.post('/api/portal/sign-up', { ...v, phone: v.phone.trim() || null }),
      );
      this.sent.set(true);
    } catch (e) {
      this.error.set(errorMessage(e, 'Could not create the account.'));
    } finally {
      this.busy.set(false);
    }
  }
}
