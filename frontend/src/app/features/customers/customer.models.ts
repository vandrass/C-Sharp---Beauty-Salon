export interface Customer {
  id: string;
  firstName: string;
  lastName: string;
  fullName: string;
  phone: string | null;
  email: string | null;
  birthDate: string | null; // yyyy-MM-dd
  notes: string | null;
  marketingConsent: boolean;
  isArchived: boolean;
  /** Personal data erased on request; the record can't be changed or restored. */
  isAnonymized?: boolean;
  version: number;
  createdAt: string;
}

export interface SaveCustomerRequest {
  firstName: string;
  lastName: string;
  phone: string | null;
  email: string | null;
  birthDate: string | null;
  notes: string | null;
  marketingConsent: boolean;
}

export const CUSTOMER_RULES = { nameMaxLength: 50, notesMaxLength: 2000 } as const;
