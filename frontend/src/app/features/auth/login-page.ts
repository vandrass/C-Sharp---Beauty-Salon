import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { SalonSettings } from '../../core/salon-settings';
import { errorMessage, problemCode } from '../../core/http/problem';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'app-login-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatCheckboxModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './login-page.html',
  styleUrl: './login-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly salon = inject(SalonSettings);
  private readonly http = inject(HttpClient);

  /** Bound from the `?returnUrl=` query parameter. */
  readonly returnUrl = input<string>();

  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
    rememberMe: [false],
  });

  readonly submitting = signal(false);
  readonly error = signal<string | null>(null);
  readonly hidePassword = signal(true);
  /** A client-portal account that hasn't confirmed its email yet: offer to send the link again. */
  readonly unconfirmed = signal(false);
  readonly resent = signal(false);

  async resendConfirmation(): Promise<void> {
    await firstValueFrom(
      this.http.post('/api/portal/resend-confirmation', { email: this.form.controls.email.value }),
    ).catch(() => undefined);
    this.resent.set(true);
  }

  async submit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    this.error.set(null);
    try {
      await this.auth.login(this.form.getRawValue());
      if (!this.auth.isCustomer()) {
        void this.salon.load();
      }
      const target = this.returnUrl();
      // Only follow local paths, never absolute URLs (open-redirect protection).
      await this.router.navigateByUrl(
        target?.startsWith('/') && !target.startsWith('//') ? target : this.auth.home(),
      );
    } catch (e) {
      this.unconfirmed.set(problemCode(e) === 'account.email_not_confirmed');
      this.error.set(errorMessage(e, 'Sign in failed.'));
    } finally {
      this.submitting.set(false);
    }
  }
}
