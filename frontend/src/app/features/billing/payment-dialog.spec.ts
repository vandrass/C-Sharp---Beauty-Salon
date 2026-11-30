import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { Invoice } from './billing.models';
import { PaymentDialog } from './payment-dialog';

const invoice = { id: 'inv1', number: '2026-0001', balance: 60, currency: 'ILS' } as Invoice;

describe('PaymentDialog', () => {
  const close = vi.fn();

  function setup() {
    TestBed.configureTestingModule({
      imports: [PaymentDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: invoice },
      ],
    });
    return {
      dialog: TestBed.createComponent(PaymentDialog).componentInstance,
      http: TestBed.inject(HttpTestingController),
    };
  }

  it('defaults to the full balance in cash', () => {
    const { dialog } = setup();
    expect(dialog.form.getRawValue()).toEqual({ method: 'Cash', amount: 60, reference: '' });
  });

  it('does not allow paying more than the balance', async () => {
    const { dialog, http } = setup();
    dialog.form.patchValue({ amount: 60.01 });

    await dialog.save();

    expect(dialog.form.controls.amount.hasError('max')).toBe(true);
    http.expectNone('/api/v1/invoices/inv1/payments');
  });

  it('records a partial card payment with a reference', async () => {
    const { dialog, http } = setup();
    dialog.form.patchValue({ method: 'Card', amount: 40, reference: ' 4580 ' });

    const saving = dialog.save();
    const req = http.expectOne('/api/v1/invoices/inv1/payments');
    expect(req.request.body).toEqual({ method: 'Card', amount: 40, reference: '4580' });
    req.flush({ ...invoice, balance: 20 });
    await saving;

    expect(close).toHaveBeenCalledWith(expect.objectContaining({ balance: 20 }));
  });
});
