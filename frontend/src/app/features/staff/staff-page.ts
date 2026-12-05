import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { catchError, combineLatest, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { DurationPipe } from '../../shared/duration.pipe';
import { PhonePipe } from '../../shared/phone.pipe';
import { StaffApi } from './staff-api';
import { StaffDialog, StaffDialogData } from './staff-dialog';
import { StaffMember, StaffSummary } from './staff.models';

@Component({
  selector: 'app-staff-page',
  imports: [
    TranslatePipe,
    RouterLink,
    DurationPipe,
    PhonePipe,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    MatSlideToggleModule,
  ],
  templateUrl: './staff-page.html',
  styleUrl: './staff-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StaffPage {
  private readonly api = inject(StaffApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);

  readonly canManage = inject(AuthService).canManageCatalog; // owner or manager
  readonly includeArchived = signal(false);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  private readonly reload = signal(0);

  readonly staff = toSignal(
    combineLatest([toObservable(this.includeArchived), toObservable(this.reload)]).pipe(
      tap(() => {
        this.loading.set(true);
        this.loadError.set(null);
      }),
      switchMap(([includeArchived]) =>
        this.api.list(includeArchived).pipe(
          catchError((e: unknown) => {
            this.loadError.set(errorMessage(e, translate('staff.couldNotLoad')));
            return of<StaffSummary[]>([]);
          }),
        ),
      ),
      tap(() => this.loading.set(false)),
    ),
    { initialValue: [] as StaffSummary[] },
  );

  create(): void {
    this.dialog
      .open<StaffDialog, StaffDialogData, StaffMember>(StaffDialog, {
        data: { usedColors: this.staff().map((s) => s.calendarColor) },
        width: '560px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) {
          this.snackBar.open(translate('staff.added', { name: saved.fullName }), undefined, {
            duration: 4000,
          });
          void this.router.navigate(['/staff', saved.id]);
        }
      });
  }

  refresh(): void {
    this.reload.update((n) => n + 1);
  }
}
