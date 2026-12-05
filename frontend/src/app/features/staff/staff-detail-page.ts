import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { PhonePipe } from '../../shared/phone.pipe';
import { StaffApi } from './staff-api';
import { StaffDialog, StaffDialogData } from './staff-dialog';
import { StaffServicesEditor } from './staff-services-editor';
import { StaffMember } from './staff.models';
import { StaffAccess } from './staff-access';
import { TimeOffEditor } from './time-off-editor';
import { WorkingHoursEditor } from './working-hours-editor';

@Component({
  selector: 'app-staff-detail-page',
  imports: [
    TranslatePipe,
    RouterLink,
    PhonePipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatTabsModule,
    MatProgressBarModule,
    WorkingHoursEditor,
    StaffServicesEditor,
    TimeOffEditor,
    StaffAccess,
  ],
  templateUrl: './staff-detail-page.html',
  styleUrl: './staff-detail-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StaffDetailPage {
  private readonly api = inject(StaffApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  /** Route parameter `:id` (component input binding). */
  readonly id = input.required<string>();

  readonly canManage = inject(AuthService).canManageCatalog;
  readonly member = signal<StaffMember | null>(null);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);

  constructor() {
    toObservable(this.id)
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.loadError.set(null);
        }),
        switchMap((id) =>
          this.api.get(id).pipe(
            catchError((e: unknown) => {
              this.loadError.set(errorMessage(e, translate('staff.couldNotLoadOne')));
              return of(null);
            }),
          ),
        ),
      )
      .subscribe((m) => {
        this.member.set(m);
        this.loading.set(false);
      });
  }

  edit(): void {
    const member = this.member();
    if (!member) {
      return;
    }
    this.dialog
      .open<StaffDialog, StaffDialogData, StaffMember>(StaffDialog, {
        data: { member },
        width: '560px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((saved) => saved && this.member.set(saved));
  }

  archive(): void {
    const member = this.member();
    if (!member) {
      return;
    }
    const request = member.isArchived ? this.api.restore(member.id) : this.api.archive(member.id);
    request.subscribe({
      next: (updated) => {
        this.member.set(updated);
        this.snackBar.open(
          translate(updated.isArchived ? 'staff.archivedName' : 'staff.restoredName', {
            name: updated.fullName,
          }),
          undefined,
          { duration: 3000 },
        );
      },
      error: (e: unknown) => this.snackBar.open(errorMessage(e), translate('common.close')),
    });
  }
}
