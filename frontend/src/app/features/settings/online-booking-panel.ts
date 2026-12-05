import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { BookingRules } from '../portal/portal.models';

/** The owner's rules for the client portal (E8-6, ADR 0011). Limits mirror OnlineBookingPolicy on the server. */
@Component({
  selector: 'app-online-booking-panel',
  imports: [
    TranslatePipe,
    ReactiveFormsModule,
    RouterLink,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatSlideToggleModule,
  ],
  template: `
    <mat-card appearance="outlined" class="ob">
      <h2>{{ 'settings.online.title' | t }}</h2>
      <p class="muted">
        {{ 'settings.online.leadBefore' | t }} <a routerLink="/book">/book</a
        >{{ 'settings.online.leadAfter' | t }}
      </p>
      <form [formGroup]="form" (ngSubmit)="save()" novalidate>
        <mat-slide-toggle formControlName="enabled">{{
          'settings.online.enabled' | t
        }}</mat-slide-toggle>
        <div class="ob__grid">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'settings.online.bookUpTo' | t }}</mat-label>
            <input matInput type="number" formControlName="maxDaysAhead" min="1" max="365" />
            <span matTextSuffix>{{ 'settings.online.daysAhead' | t }}</span>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'settings.online.minNotice' | t }}</mat-label>
            <input
              matInput
              type="number"
              formControlName="minNoticeHours"
              min="0"
              max="168"
              step="0.5"
            />
            <span matTextSuffix>{{ 'settings.online.hours' | t }}</span>
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'settings.online.cancelUpTo' | t }}</mat-label>
            <input matInput type="number" formControlName="cancellationHours" min="0" max="168" />
            <span matTextSuffix>{{ 'settings.online.hoursBefore' | t }}</span>
          </mat-form-field>
        </div>
        <mat-slide-toggle formControlName="requiresApproval">
          {{ 'settings.online.approval' | t }}
        </mat-slide-toggle>
        @if (error(); as message) {
          <p class="form-error" role="alert">{{ message }}</p>
        }
        @if (canEdit()) {
          <div class="ob__actions">
            <button
              mat-flat-button
              type="submit"
              [disabled]="form.pristine || form.invalid || saving()"
            >
              {{ 'common.save' | t }}
            </button>
          </div>
        }
      </form>
    </mat-card>
  `,
  styles: `
    .ob {
      padding: 16px 20px 20px;
    }
    h2 {
      font: var(--mat-sys-title-medium);
      margin: 0 0 4px;
    }
    a {
      color: var(--mat-sys-primary);
    }
    form {
      display: flex;
      flex-direction: column;
      gap: 12px;
      margin-top: 8px;
    }
    .ob__grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(170px, 1fr));
      gap: 0 12px;
    }
    .ob__actions {
      display: flex;
      flex-direction: row;
      justify-content: flex-end;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OnlineBookingPanel {
  private readonly http = inject(HttpClient);
  private readonly snackBar = inject(MatSnackBar);
  readonly canEdit = input(false);

  readonly form = inject(FormBuilder).nonNullable.group({
    enabled: [true],
    maxDaysAhead: [60, [Validators.required, Validators.min(1), Validators.max(365)]],
    minNoticeHours: [2, [Validators.required, Validators.min(0), Validators.max(168)]],
    cancellationHours: [24, [Validators.required, Validators.min(0), Validators.max(168)]],
    requiresApproval: [false],
  });
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  private version = 0;

  constructor() {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      this.apply(
        await firstValueFrom(this.http.get<BookingRules>('/api/v1/settings/online-booking')),
      );
    } catch (e) {
      this.error.set(errorMessage(e, translate('settings.online.couldNotLoad')));
    }
  }

  private apply(rules: BookingRules): void {
    this.version = rules.version;
    this.form.reset({
      enabled: rules.enabled,
      maxDaysAhead: rules.maxDaysAhead,
      minNoticeHours: rules.minNoticeMinutes / 60,
      cancellationHours: rules.cancellationHours,
      requiresApproval: rules.requiresApproval,
    });
    if (!this.canEdit()) this.form.disable();
  }

  async save(): Promise<void> {
    if (this.form.invalid) return;
    this.saving.set(true);
    this.error.set(null);
    const v = this.form.getRawValue();
    try {
      const saved = await firstValueFrom(
        this.http.put<BookingRules>('/api/v1/settings/online-booking', {
          enabled: v.enabled,
          maxDaysAhead: v.maxDaysAhead,
          minNoticeMinutes: Math.round(v.minNoticeHours * 60),
          cancellationHours: v.cancellationHours,
          requiresApproval: v.requiresApproval,
          version: this.version,
        }),
      );
      this.apply(saved);
      this.snackBar.open(translate('settings.online.saved'), undefined, { duration: 3000 });
    } catch (e) {
      this.error.set(errorMessage(e, translate('settings.online.couldNotSave')));
    } finally {
      this.saving.set(false);
    }
  }
}
