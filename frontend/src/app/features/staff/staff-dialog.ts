import { TranslatePipe } from '../../core/i18n/i18n';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { StaffApi } from './staff-api';
import { STAFF_COLORS, STAFF_RULES, SaveStaffRequest, StaffMember } from './staff.models';

export interface StaffDialogData {
  member?: StaffMember;
  /** Colours already used, so a new person gets a different one by default. */
  usedColors?: string[];
}

@Component({
  selector: 'app-staff-dialog',
  imports: [
    TranslatePipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule,
  ],
  templateUrl: './staff-dialog.html',
  styleUrl: './staff-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StaffDialog {
  private readonly api = inject(StaffApi);
  private readonly dialogRef = inject<MatDialogRef<StaffDialog, StaffMember>>(MatDialogRef);
  private readonly data = inject<StaffDialogData>(MAT_DIALOG_DATA);

  readonly colors = STAFF_COLORS;
  readonly rules = STAFF_RULES;
  readonly isEdit = this.data.member !== undefined;
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = inject(FormBuilder).nonNullable.group({
    firstName: [
      this.data.member?.firstName ?? '',
      [Validators.required, Validators.maxLength(STAFF_RULES.nameMaxLength)],
    ],
    lastName: [
      this.data.member?.lastName ?? '',
      [Validators.required, Validators.maxLength(STAFF_RULES.nameMaxLength)],
    ],
    jobTitle: [
      this.data.member?.jobTitle ?? '',
      Validators.maxLength(STAFF_RULES.jobTitleMaxLength),
    ],
    phone: [this.data.member?.phone ?? ''],
    email: [this.data.member?.email ?? '', Validators.email],
    calendarColor: [
      this.data.member?.calendarColor ?? this.firstUnusedColor(),
      [Validators.required, Validators.pattern(/^#[0-9A-Fa-f]{6}$/)],
    ],
  });

  async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const request: SaveStaffRequest = {
      firstName: v.firstName.trim(),
      lastName: v.lastName.trim(),
      jobTitle: v.jobTitle.trim() || null,
      phone: v.phone.trim() || null,
      email: v.email.trim() || null,
      calendarColor: v.calendarColor,
    };

    this.saving.set(true);
    this.error.set(null);
    try {
      const existing = this.data.member;
      const saved = await firstValueFrom(
        existing
          ? this.api.update(existing.id, request, existing.version)
          : this.api.create(request),
      );
      this.dialogRef.close(saved);
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.saving.set(false);
    }
  }

  private firstUnusedColor(): string {
    const used = new Set((this.data.usedColors ?? []).map((c) => c.toUpperCase()));
    return STAFF_COLORS.find((c) => !used.has(c)) ?? STAFF_COLORS[0];
  }
}
