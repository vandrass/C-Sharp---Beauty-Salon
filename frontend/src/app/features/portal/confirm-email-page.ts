import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';

/** Opened from the sign-up email: confirms the address, signs in and continues to booking. */
@Component({
  selector: 'app-confirm-email-page',
  imports: [
    TranslatePipe,
    RouterLink,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  template: `
    <div class="login">
      <mat-card appearance="outlined" class="login__card">
        @if (!error()) {
          <mat-progress-bar mode="indeterminate" />
        }
        <mat-card-header>
          <mat-icon mat-card-avatar class="login__logo" aria-hidden="true">verified</mat-icon>
          <mat-card-title>{{ 'portal.confirm.title' | t }}</mat-card-title>
        </mat-card-header>
        @if (error(); as message) {
          <mat-card-content class="login__fields">
            <p class="login__error" role="alert">{{ message }}</p>
          </mat-card-content>
          <mat-card-actions
            ><a mat-button routerLink="/login">{{ 'auth.signIn' | t }}</a></mat-card-actions
          >
        }
      </mat-card>
    </div>
  `,
  styleUrl: '../auth/login-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmEmailPage implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly email = input<string>('');
  readonly token = input<string>('');
  readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      await this.auth.confirmEmail(this.email(), this.token());
      await this.router.navigate(['/book'], { queryParams: { welcome: 1 } });
    } catch (e) {
      this.error.set(errorMessage(e, translate('portal.confirm.invalid')));
    }
  }
}
