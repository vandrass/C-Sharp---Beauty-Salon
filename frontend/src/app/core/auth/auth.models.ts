export type Role = 'Owner' | 'Manager' | 'Receptionist' | 'Staff';

export interface CurrentUser {
  id: string;
  email: string;
  displayName: string;
  roles: Role[];
}

export interface LoginRequest {
  email: string;
  password: string;
  rememberMe: boolean;
}
