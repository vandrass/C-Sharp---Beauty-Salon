import { translate } from '../../core/i18n/i18n';
export type InvoiceStatus = 'Draft' | 'Issued' | 'Void';
export type PaymentStatus = 'Unpaid' | 'PartiallyPaid' | 'Paid' | 'Refunded';
export type DiscountType = 'None' | 'Percent' | 'Amount';
export type PaymentMethod = 'Cash' | 'Card' | 'BankTransfer' | 'Other';

export interface InvoiceSummary {
  id: string;
  number: string | null;
  status: InvoiceStatus;
  paymentStatus: PaymentStatus;
  customerId: string;
  customerName: string;
  issueDate: string | null;
  total: number;
  paidAmount: number;
  balance: number;
  currency: string;
  createdAt: string;
  /** Receipt imported from the old app ("L-38"); see Settings → Data import. */
  isLegacy?: boolean;
}

export interface InvoiceLine {
  id: string;
  appointmentId: string | null;
  description: string;
  serviceDate: string | null;
  staffName: string | null;
  quantity: number;
  unitPrice: number;
  amount: number;
}

export interface Payment {
  id: string;
  method: PaymentMethod;
  amount: number;
  reference: string | null;
  paidAt: string;
}

export interface Refund {
  id: string;
  method: PaymentMethod;
  amount: number;
  reason: string;
  refundedAt: string;
}

export interface Invoice extends InvoiceSummary {
  customerPhone: string | null;
  customerEmail: string | null;
  pricesIncludeTax: boolean;
  taxPercent: number;
  discountType: DiscountType;
  discountValue: number;
  subtotal: number;
  discountAmount: number;
  netAmount: number;
  taxAmount: number;
  issuedAt: string | null;
  voidReason: string | null;
  lines: InvoiceLine[];
  payments: Payment[];
  refunds: Refund[];
  refundedAmount: number;
  refundableAmount: number;
  version: number;
}

export const PAYMENT_METHODS: { value: PaymentMethod; label: string; icon: string }[] = [
  { value: 'Cash', label: translate('billing.methods.Cash'), icon: 'payments' },
  { value: 'Card', label: translate('billing.methods.Card'), icon: 'credit_card' },
  {
    value: 'BankTransfer',
    label: translate('billing.methods.BankTransfer'),
    icon: 'account_balance',
  },
  { value: 'Other', label: translate('billing.methods.Other'), icon: 'more_horiz' },
];

export const PAYMENT_STATUS_LABELS: Record<PaymentStatus, string> = {
  Unpaid: translate('billing.state.Unpaid'),
  PartiallyPaid: translate('billing.state.PartiallyPaid'),
  Paid: translate('billing.state.Paid'),
  Refunded: translate('billing.state.Refunded'),
};

/** One label for the list: drafts and voids by status, issued invoices by payment state. */
export function invoiceState(i: Pick<InvoiceSummary, 'status' | 'paymentStatus'>): {
  label: string;
  tone: 'draft' | 'open' | 'partial' | 'paid' | 'void' | 'refunded';
} {
  if (i.status === 'Draft') return { label: translate('billing.state.Draft'), tone: 'draft' };
  if (i.status === 'Void') return { label: translate('billing.state.Void'), tone: 'void' };
  if (i.paymentStatus === 'Refunded')
    return { label: translate('billing.state.Refunded'), tone: 'refunded' };
  if (i.paymentStatus === 'Paid') return { label: translate('billing.state.Paid'), tone: 'paid' };
  if (i.paymentStatus === 'PartiallyPaid')
    return { label: translate('billing.state.PartiallyPaid'), tone: 'partial' };
  return { label: translate('billing.state.Unpaid'), tone: 'open' };
}
