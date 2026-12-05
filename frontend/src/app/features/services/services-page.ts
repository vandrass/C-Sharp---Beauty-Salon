import { SalonSettings } from '../../core/salon-settings';
import { BreakpointObserver } from '@angular/cdk/layout';
import { CurrencyPipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import {
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  map,
  of,
  startWith,
  switchMap,
  tap,
} from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { DurationPipe } from '../../shared/duration.pipe';
import { SalonService } from './service.models';
import { ServiceDialog, ServiceDialogData } from './service-dialog';
import { ServicesApi } from './services-api';

@Component({
  selector: 'app-services-page',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    NgTemplateOutlet,
    DurationPipe,
    FormsModule,
    MatTableModule,
    MatCardModule,
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatInputModule,
    MatSlideToggleModule,
    MatProgressBarModule,
    MatMenuModule,
  ],
  templateUrl: './services-page.html',
  styleUrl: './services-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ServicesPage {
  private readonly api = inject(ServicesApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  readonly currency = inject(SalonSettings).currency;
  readonly canManage = inject(AuthService).canManageCatalog;
  readonly columns = ['name', 'duration', 'price', 'status', 'actions'];

  /** Table on wide screens, cards on phones. */
  readonly isWide = toSignal(
    inject(BreakpointObserver)
      .observe('(min-width: 768px)')
      .pipe(map((s) => s.matches)),
    { initialValue: true },
  );

  readonly search = signal('');
  readonly includeArchived = signal(false);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  private readonly reload = signal(0);

  readonly services = toSignal(
    combineLatest([
      toObservable(this.search).pipe(debounceTime(250), distinctUntilChanged(), startWith('')),
      toObservable(this.includeArchived),
      toObservable(this.reload),
    ]).pipe(
      tap(() => {
        this.loading.set(true);
        this.loadError.set(null);
      }),
      switchMap(([search, includeArchived]) =>
        this.api.list({ search, includeArchived }).pipe(
          catchError((e: unknown) => {
            this.loadError.set(errorMessage(e, translate('services.couldNotLoad')));
            return of<SalonService[]>([]);
          }),
        ),
      ),
      tap(() => this.loading.set(false)),
    ),
    { initialValue: [] as SalonService[] },
  );

  openDialog(service?: SalonService): void {
    const ref = this.dialog.open<ServiceDialog, ServiceDialogData, SalonService>(ServiceDialog, {
      data: { service },
      width: '520px',
      maxWidth: '95vw',
      autoFocus: 'first-tabbable',
    });
    ref.afterClosed().subscribe((saved) => {
      if (saved) {
        this.snackBar.open(translate('list.saved', { name: saved.name }), undefined, {
          duration: 3000,
        });
        this.refresh();
      }
    });
  }

  archive(service: SalonService): void {
    this.api.archive(service.id).subscribe({
      next: () => {
        const ref = this.snackBar.open(
          translate('list.archivedName', { name: service.name }),
          translate('list.undo'),
          { duration: 5000 },
        );
        ref.onAction().subscribe(() => this.restore(service));
        this.refresh();
      },
      error: (e: unknown) => this.snackBar.open(errorMessage(e), translate('common.close')),
    });
  }

  restore(service: SalonService): void {
    this.api.restore(service.id).subscribe({
      next: () => {
        this.snackBar.open(translate('list.restoredName', { name: service.name }), undefined, {
          duration: 3000,
        });
        this.refresh();
      },
      error: (e: unknown) => this.snackBar.open(errorMessage(e), translate('common.close')),
    });
  }

  refresh(): void {
    this.reload.update((n) => n + 1);
  }
}
