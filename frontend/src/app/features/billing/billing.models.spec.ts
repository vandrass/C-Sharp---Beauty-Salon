import { invoiceState } from './billing.models';

describe('invoiceState', () => {
  it.each([
    ['Draft', 'Unpaid', 'Draft', 'draft'],
    ['Issued', 'Unpaid', 'Unpaid', 'open'],
    ['Issued', 'PartiallyPaid', 'Partly paid', 'partial'],
    ['Issued', 'Paid', 'Paid', 'paid'],
    ['Void', 'Unpaid', 'Void', 'void'],
    ['Issued', 'Refunded', 'Refunded', 'refunded'],
  ] as const)('%s + %s → %s', (status, paymentStatus, label, tone) => {
    expect(invoiceState({ status, paymentStatus })).toEqual({ label, tone });
  });
});
