import { TranslatePipe } from '../../core/i18n/i18n';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';

@Component({
  selector: 'app-forgot-password-page',
  imports: [
    TranslatePipe,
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
          <mat-icon mat-card-avatar class="login__logo" aria-hidden="true">lock_reset</mat-icon>
          <mat-card-title>{{ 'auth.forgotTitle' | t }}</mat-card-title>
          <mat-card-subtitle>{{ 'auth.forgotSubtitle' | t }}</mat-card-subtitle>
        </mat-card-header>
        @if (sent()) {
          <mat-card-content class="login__fields">
            <p role="status">{{ 'auth.forgotSent' | t: { email: form.controls.email.value } }}</p>
          </mat-card-content>
          <mat-card-actions
            ><a mat-button routerLink="/login">{{ 'auth.backToSignIn' | t }}</a></mat-card-actions
          >
        } @else {
          <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
            <mat-card-content class="login__fields">
              <mat-form-field appearance="outline">
                <mat-label>{{ 'common.email' | t }}</mat-label>
                <input
                  matInput
                  type="email"
                  formControlName="email"
                  autocomplete="username"
                  required
                />
                @if (form.controls.email.invalid) {
                  <mat-error>{{ 'auth.accountEmail' | t }}</mat-error>
                }
              </mat-form-field>
              @if (error(); as message) {
                <p class="login__error" role="alert">{{ message }}</p>
              }
            </mat-card-content>
            <mat-card-actions class="actions-row">
              <a mat-button routerLink="/login">{{ 'common.back' | t }}</a>
              <button mat-flat-button type="submit" [disabled]="busy()">
                {{ 'auth.sendLink' | t }}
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
export class ForgotPasswordPage {
  private readonly http = inject(HttpClient);
  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });
  readonly sent = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    try {
      await firstValueFrom(this.http.post('/api/auth/forgot-password', this.form.getRawValue()));
      this.sent.set(true);
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}
