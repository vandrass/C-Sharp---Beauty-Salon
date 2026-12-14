import { translate } from './i18n/i18n';
import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface SalonProfile {
  name: string;
  address: string | null;
  phone: string | null;
  email: string | null;
  businessId: string | null;
  currency: string;
  pricesIncludeTax: boolean;
  receiptFooter: string | null;
  timeZone: string;
  version: number;
  /** Language of emails to people without their own choice (ADR 0013). */
  language: string;
}

/** Salon-wide settings (currency, name) shared by every page. Loaded after sign-in. */
@Injectable({ providedIn: 'root' })
export class SalonSettings {
  private readonly http = inject(HttpClient);
  readonly profile = signal<SalonProfile | null>(null);
  readonly currency = computed(() => this.profile()?.currency ?? 'ILS');
  readonly name = computed(() => this.profile()?.name ?? translate('app.name'));

  async load(): Promise<void> {
    try {
      this.profile.set(await firstValueFrom(this.http.get<SalonProfile>('/api/v1/settings/salon')));
    } catch {
      // Not signed in yet, or offline: keep defaults.
    }
  }
}
