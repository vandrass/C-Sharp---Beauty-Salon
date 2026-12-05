import { BreakpointObserver } from '@angular/cdk/layout';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import {
  catchError,
  combineLatest,
  debounceTime,
  distinctUntilChanged,
  map,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { Paged } from '../../shared/paged';
import { PhonePipe } from '../../shared/phone.pipe';
import { Customer } from './customer.models';
import { CustomerDialog, CustomerDialogData } from './customer-dialog';
import { AnonymizeDialog } from './anonymize-dialog';
import { CustomersApi } from './customers-api';

const EMPTY: Paged<Customer> = { items: [], page: 1, pageSize: 25, total: 0 };

@Component({
  selector: 'app-customers-page',
  imports: [
    TranslatePipe,
    DatePipe,
    NgTemplateOutlet,
    PhonePipe,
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
    MatPaginatorModule,
    MatTooltipModule,
  ],
  templateUrl: './customers-page.html',
  styleUrl: './customers-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomersPage {
  private readonly api = inject(CustomersApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  private readonly auth = inject(AuthService);

  readonly canManage = computed(() => this.auth.hasAnyRole('Owner', 'Manager', 'Receptionist'));
  readonly canHandlePrivacy = this.auth.canHandlePrivacy;
  readonly columns = ['name', 'phone', 'email', 'since', 'actions'];

  readonly isWide = toSignal(
    inject(BreakpointObserver)
      .observe('(min-width: 768px)')
      .pipe(map((s) => s.matches)),
    { initialValue: true },
  );

  readonly search = signal('');
  readonly includeArchived = signal(false);
  readonly page = signal(1);
  readonly pageSize = signal(25);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  private readonly reload = signal(0);

  private readonly debouncedSearch = toObservable(this.search).pipe(
    debounceTime(250),
    distinctUntilChanged(),
    tap(() => this.page.set(1)), // new search → back to the first page
  );

  readonly result = toSignal(
    combineLatest([
      this.debouncedSearch,
      toObservable(this.includeArchived),
      toObservable(this.page),
      toObservable(this.pageSize),
      toObservable(this.reload),
    ]).pipe(
      debounceTime(0), // collapse the page reset + search change into one request
      tap(() => {
        this.loading.set(true);
        this.loadError.set(null);
      }),
      switchMap(([search, includeArchived, page, pageSize]) =>
        this.api.list({ search, includeArchived, page, pageSize }).pipe(
          catchError((e: unknown) => {
            this.loadError.set(errorMessage(e, translate('customers.couldNotLoad')));
            return of(EMPTY);
          }),
        ),
      ),
      tap(() => this.loading.set(false)),
    ),
    { initialValue: EMPTY },
  );

  readonly customers = computed(() => this.result().items);

  onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.page.set(event.pageIndex + 1);
  }

  openDialog(customer?: Customer): void {
    this.dialog
      .open<CustomerDialog, CustomerDialogData, Customer>(CustomerDialog, {
        data: { customer },
        width: '560px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) {
          this.snackBar.open(
            translate('customers.savedName', { name: saved.fullName }),
            undefined,
            { duration: 3000 },
          );
          this.refresh();
        }
      });
  }

  archive(customer: Customer): void {
    this.api.archive(customer.id).subscribe({
      next: () => {
        this.snackBar
          .open(
            translate('customers.archivedName', { name: customer.fullName }),
            translate('list.undo'),
            { duration: 5000 },
          )
          .onAction()
          .subscribe(() => this.restore(customer));
        this.refresh();
      },
      error: (e: unknown) => this.snackBar.open(errorMessage(e), translate('common.close')),
    });
  }

  exportUrl(customer: Customer): string {
    return this.api.exportUrl(customer.id);
  }

  anonymize(customer: Customer): void {
    this.dialog
      .open(AnonymizeDialog, { data: customer, width: '480px', maxWidth: '95vw' })
      .afterClosed()
      .subscribe((done) => {
        if (done) {
          this.snackBar.open(translate('customers.erased'), undefined, { duration: 3000 });
          this.reload.update((n) => n + 1);
        }
      });
  }

  restore(customer: Customer): void {
    this.api.restore(customer.id).subscribe({
      next: () => {
        this.snackBar.open(
          translate('customers.restoredName', { name: customer.fullName }),
          undefined,
          { duration: 3000 },
        );
        this.refresh();
      },
      error: (e: unknown) => this.snackBar.open(errorMessage(e), translate('common.close')),
    });
  }

  refresh(): void {
    this.reload.update((n) => n + 1);
  }
}
