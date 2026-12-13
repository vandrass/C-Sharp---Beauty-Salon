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
  /** Language for emails to this customer ("en", "he", "ru"); null means the salon's language. */
  preferredLanguage?: string | null;
}

export interface SaveCustomerRequest {
  firstName: string;
  lastName: string;
  phone: string | null;
  email: string | null;
  birthDate: string | null;
  notes: string | null;
  marketingConsent: boolean;
  preferredLanguage: string | null;
}

export const CUSTOMER_RULES = { nameMaxLength: 50, notesMaxLength: 2000 } as const;
