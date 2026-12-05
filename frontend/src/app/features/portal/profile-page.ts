import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';

interface MyProfile {
  firstName: string;
  lastName: string;
  email: string;
  phone: string | null;
  birthDate: string | null;
  marketingConsent: boolean;
  version: number;
}

/** The customer's own details, consent and data (E8-8): edit, download, or delete the account. */
@Component({
  selector: 'app-profile-page',
  imports: [
    TranslatePipe,
    FormsModule,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
  ],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePage {
  private readonly http = inject(HttpClient);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);

  readonly form = inject(FormBuilder).nonNullable.group({
    firstName: ['', [Validators.required, Validators.maxLength(50)]],
    lastName: ['', [Validators.required, Validators.maxLength(50)]],
    phone: [''],
    birthDate: [''],
    marketingConsent: [false],
  });
  readonly email = signal('');
  readonly loaded = signal(false);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly deleting = signal(false);
  readonly deleteError = signal<string | null>(null);
  deletePassword = '';
  private version = 0;

  constructor() {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      this.apply(await firstValueFrom(this.http.get<MyProfile>('/api/portal/profile')));
      this.loaded.set(true);
    } catch (e) {
      this.error.set(errorMessage(e, translate('portal.profile.couldNotLoad')));
    }
  }

  private apply(p: MyProfile): void {
    this.version = p.version;
    this.email.set(p.email);
    this.form.reset({
      firstName: p.firstName,
      lastName: p.lastName,
      phone: p.phone ?? '',
      birthDate: p.birthDate ?? '',
      marketingConsent: p.marketingConsent,
    });
  }

  async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    const v = this.form.getRawValue();
    try {
      const saved = await firstValueFrom(
        this.http.put<MyProfile>('/api/portal/profile', {
          ...v,
          phone: v.phone.trim() || null,
          birthDate: v.birthDate || null,
          version: this.version,
        }),
      );
      this.apply(saved);
      await this.auth.restoreSession(); // the name in the menu
      this.snackBar.open(translate('portal.profile.saved'), undefined, { duration: 3000 });
    } catch (e) {
      this.error.set(errorMessage(e, translate('portal.profile.couldNotSave')));
    } finally {
      this.saving.set(false);
    }
  }

  async deleteAccount(): Promise<void> {
    this.deleteError.set(null);
    try {
      await firstValueFrom(
        this.http.post('/api/portal/profile/delete', { password: this.deletePassword }),
      );
      this.auth.clearSession();
      this.snackBar.open(translate('portal.profile.deleted'), undefined, { duration: 5000 });
      await this.router.navigate(['/book']);
    } catch (e) {
      this.deleteError.set(errorMessage(e, translate('portal.profile.couldNotDelete')));
    }
  }
}
