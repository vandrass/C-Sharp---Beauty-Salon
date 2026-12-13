import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { LANGUAGES } from '../../core/i18n/languages';
import { SalonProfile, SalonSettings } from '../../core/salon-settings';
import { asDate, today } from '../calendar/time';
import { DataImportPanel } from './data-import-panel';
import { OnlineBookingPanel } from './online-booking-panel';

interface TaxRate {
  id: string;
  percent: number;
  validFrom: string;
  isCurrent: boolean;
  canDelete: boolean;
}

@Component({
  selector: 'app-settings-page',
  imports: [
    TranslatePipe,
    DataImportPanel,
    OnlineBookingPanel,
    DatePipe,
    ReactiveFormsModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatCheckboxModule,
    MatButtonModule,
    MatIconModule,
    MatSelectModule,
  ],
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage {
  private readonly http = inject(HttpClient);
  private readonly salon = inject(SalonSettings);
  private readonly snackBar = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);

  readonly canEdit = inject(AuthService).canManageSettings;
  readonly languages = LANGUAGES;
  readonly asDate = asDate;
  readonly today = today();
  readonly rates = signal<TaxRate[]>([]);
  readonly saving = signal(false);
  private version = 0;

  readonly profile = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    address: [''],
    phone: [''],
    email: ['', Validators.email],
    businessId: [''],
    currency: ['ILS', [Validators.required, Validators.pattern(/^[A-Za-z]{3}$/)]],
    pricesIncludeTax: [true],
    receiptFooter: [''],
    language: ['en'],
  });

  readonly newRate = this.fb.nonNullable.group({
    percent: [18, [Validators.required, Validators.min(0), Validators.max(50)]],
    validFrom: [today(), Validators.required],
  });

  constructor() {
    void this.load();
  }

  async load(): Promise<void> {
    const [profile, rates] = await Promise.all([
      firstValueFrom(this.http.get<SalonProfile>('/api/v1/settings/salon')),
      firstValueFrom(this.http.get<TaxRate[]>('/api/v1/settings/tax-rates')),
    ]);
    this.version = profile.version;
    this.profile.reset({
      name: profile.name,
      address: profile.address ?? '',
      phone: profile.phone ?? '',
      email: profile.email ?? '',
      businessId: profile.businessId ?? '',
      currency: profile.currency,
      pricesIncludeTax: profile.pricesIncludeTax,
      receiptFooter: profile.receiptFooter ?? '',
      language: profile.language ?? 'en',
    });
    if (!this.canEdit()) {
      this.profile.disable();
    }
    this.rates.set(rates);
  }

  async saveProfile(): Promise<void> {
    if (this.profile.invalid || this.saving()) {
      this.profile.markAllAsTouched();
      return;
    }
    const v = this.profile.getRawValue();
    this.saving.set(true);
    try {
      const saved = await firstValueFrom(
        this.http.put<SalonProfile>('/api/v1/settings/salon', {
          ...v,
          currency: v.currency.toUpperCase(),
          address: v.address.trim() || null,
          phone: v.phone.trim() || null,
          email: v.email.trim() || null,
          businessId: v.businessId.trim() || null,
          receiptFooter: v.receiptFooter.trim() || null,
          version: this.version,
        }),
      );
      this.version = saved.version;
      this.salon.profile.set(saved);
      this.profile.markAsPristine();
      this.snackBar.open(translate('settings.saved'), undefined, { duration: 3000 });
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    } finally {
      this.saving.set(false);
    }
  }

  async addRate(): Promise<void> {
    if (this.newRate.invalid) {
      this.newRate.markAllAsTouched();
      return;
    }
    try {
      await firstValueFrom(
        this.http.post('/api/v1/settings/tax-rates', this.newRate.getRawValue()),
      );
      this.rates.set(await firstValueFrom(this.http.get<TaxRate[]>('/api/v1/settings/tax-rates')));
      this.snackBar.open(translate('settings.rateScheduled'), undefined, { duration: 3000 });
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    }
  }

  async deleteRate(rate: TaxRate): Promise<void> {
    try {
      await firstValueFrom(this.http.delete(`/api/v1/settings/tax-rates/${rate.id}`));
      this.rates.update((list) => list.filter((r) => r.id !== rate.id));
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    }
  }
}
