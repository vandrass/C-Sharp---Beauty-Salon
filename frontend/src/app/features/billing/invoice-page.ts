import { CurrencyPipe, DatePipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { Observable, catchError, firstValueFrom, of, switchMap, tap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { PhonePipe } from '../../shared/phone.pipe';
import { asDate } from '../calendar/time';
import { BillingApi } from './billing-api';
import { DiscountType, Invoice, PAYMENT_METHODS, invoiceState } from './billing.models';
import { PaymentDialog } from './payment-dialog';
import { RefundDialog } from './refund-dialog';

@Component({
  selector: 'app-invoice-page',
  imports: [
    TranslatePipe,
    CurrencyPipe,
    DatePipe,
    PercentPipe,
    PhonePipe,
    FormsModule,
    RouterLink,
    MatCardModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './invoice-page.html',
  styleUrl: './invoice-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class InvoicePage {
  private readonly api = inject(BillingApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);

  /** Route parameter `:id`. */
  readonly id = input.required<string>();

  readonly canBill = this.auth.canBill;
  readonly canVoid = this.auth.canVoidInvoices;
  readonly canRefund = this.auth.canRefund;
  readonly state = invoiceState;
  readonly asDate = asDate;
  readonly methodLabel = Object.fromEntries(PAYMENT_METHODS.map((m) => [m.value, m.label]));

  readonly invoice = signal<Invoice | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  // Discount editor (drafts only)
  discountType: DiscountType = 'None';
  discountValue = 0;
  readonly voiding = signal(false);
  voidReason = '';

  readonly canEdit = computed(() => this.canBill() && this.invoice()?.status === 'Draft');
  readonly canPay = computed(() => {
    const i = this.invoice();
    return this.canBill() && i?.status === 'Issued' && i.balance > 0;
  });

  constructor() {
    toObservable(this.id)
      .pipe(
        tap(() => this.loading.set(true)),
        switchMap((id) =>
          this.api.get(id).pipe(
            catchError((e: unknown) => {
              this.error.set(errorMessage(e, translate('billing.invoice.couldNotLoad')));
              return of(null);
            }),
          ),
        ),
      )
      .subscribe((invoice) => {
        this.set(invoice);
        this.loading.set(false);
      });
  }

  applyDiscount(): void {
    const i = this.invoice();
    if (i) {
      void this.run(
        this.api.setDiscount(
          i,
          this.discountType,
          this.discountType === 'None' ? 0 : Number(this.discountValue),
        ),
      );
    }
  }

  issue(): void {
    const i = this.invoice();
    if (i) {
      void this.run(this.api.issue(i), (issued) =>
        translate('billing.invoice.issuedToast', { number: issued.number }),
      );
    }
  }

  pay(): void {
    this.dialog
      .open<PaymentDialog, Invoice, Invoice>(PaymentDialog, {
        data: this.invoice()!,
        width: '480px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((updated) => {
        if (updated) {
          this.set(updated);
          this.snackBar.open(
            translate(
              updated.balance === 0
                ? 'billing.invoice.paidInFull'
                : 'billing.invoice.paymentRecorded',
            ),
            undefined,
            { duration: 3000 },
          );
        }
      });
  }

  refund(): void {
    this.dialog
      .open<RefundDialog, Invoice, Invoice>(RefundDialog, {
        data: this.invoice()!,
        width: '480px',
        maxWidth: '95vw',
      })
      .afterClosed()
      .subscribe((updated) => {
        if (updated) {
          this.set(updated);
          this.snackBar.open(translate('billing.invoice.refundRecorded'), undefined, {
            duration: 3000,
          });
        }
      });
  }

  // Email receipt (issued invoices)
  readonly emailing = signal(false);
  emailTo = '';

  startEmail(): void {
    this.emailTo = this.invoice()?.customerEmail ?? '';
    this.emailing.set(true);
  }

  async sendEmail(): Promise<void> {
    const i = this.invoice();
    if (!i || !this.emailTo.trim()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.email(i.id, this.emailTo.trim()));
      this.snackBar.open(
        translate('billing.invoice.emailQueued', { email: this.emailTo.trim() }),
        undefined,
        {
          duration: 4000,
        },
      );
      this.emailing.set(false);
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  confirmVoid(): void {
    const i = this.invoice();
    if (i) {
      void this.run(this.api.void(i.id, this.voidReason.trim() || null), () =>
        translate('billing.invoice.voidedToast'),
      ).then(() => this.voiding.set(false));
    }
  }

  async deleteDraft(): Promise<void> {
    const i = this.invoice();
    if (!i) return;
    try {
      await firstValueFrom(this.api.deleteDraft(i.id));
      this.snackBar.open(translate('billing.invoice.draftDeleted'), undefined, { duration: 3000 });
      await this.router.navigate(['/billing']);
    } catch (e) {
      this.error.set(errorMessage(e));
    }
  }

  pdfUrl(): string {
    return this.api.pdfUrl(this.id());
  }

  private set(invoice: Invoice | null): void {
    this.invoice.set(invoice);
    if (invoice) {
      this.discountType = invoice.discountType;
      this.discountValue = invoice.discountValue;
    }
  }

  private async run(request: Observable<Invoice>, message?: (i: Invoice) => string): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      const updated = await firstValueFrom(request);
      this.set(updated);
      if (message) {
        this.snackBar.open(message(updated), undefined, { duration: 3000 });
      }
    } catch (e) {
      this.error.set(errorMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}
