export type Role = 'Owner' | 'Manager' | 'Receptionist' | 'Staff' | 'Customer';

/** Roles of salon employees; a staff invitation can only grant these. */
export type StaffRole = Exclude<Role, 'Customer'>;

export interface CurrentUser {
  id: string;
  email: string;
  displayName: string;
  roles: Role[];
  staffMemberId?: string | null;
  /** Client-portal accounts: the linked customer record (ADR 0011). */
  customerId?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
  rememberMe: boolean;
}
