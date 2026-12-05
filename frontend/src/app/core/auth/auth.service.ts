import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CurrentUser, LoginRequest, Role } from './auth.models';

/**
 * Session state for the signed-in staff member.
 * Auth uses an HttpOnly cookie set by the API (BFF pattern), so no token is ever stored in JavaScript.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly user = signal<CurrentUser | null>(null);

  readonly currentUser = this.user.asReadonly();
  readonly isAuthenticated = computed(() => this.user() !== null);
  /** A client-portal customer: never sees the back office. */
  readonly isCustomer = computed(() => this.hasAnyRole('Customer'));
  /** Where a signed-in user starts: the back office for staff, their appointments for customers. */
  readonly home = computed(() => (this.isCustomer() ? '/my/appointments' : '/'));
  readonly canManageCatalog = computed(() => this.hasAnyRole('Owner', 'Manager'));
  readonly canManageSchedule = computed(() => this.hasAnyRole('Owner', 'Manager', 'Receptionist'));
  readonly canBill = computed(() => this.hasAnyRole('Owner', 'Manager', 'Receptionist'));
  readonly canVoidInvoices = computed(() => this.hasAnyRole('Owner', 'Manager'));
  readonly canRefund = computed(() => this.hasAnyRole('Owner', 'Manager'));
  readonly isOwner = computed(() => this.hasAnyRole('Owner'));
  readonly canManageSettings = computed(() => this.hasAnyRole('Owner', 'Manager'));
  readonly canViewReports = computed(() => this.hasAnyRole('Owner', 'Manager'));
  /** Export / anonymize a customer's personal data (privacy requests). */
  readonly canHandlePrivacy = computed(() => this.hasAnyRole('Owner'));
  /** Signed-in account is linked to a staff member, so it has a "My day". */
  readonly hasMyDay = computed(() => !!this.user()?.staffMemberId);

  /** Called once at startup: restores the session if the auth cookie is still valid. */
  async restoreSession(): Promise<void> {
    try {
      this.user.set(await firstValueFrom(this.http.get<CurrentUser>('/api/auth/me')));
    } catch {
      this.user.set(null);
    }
  }

  async login(request: LoginRequest): Promise<CurrentUser> {
    const user = await firstValueFrom(this.http.post<CurrentUser>('/api/auth/login', request));
    this.user.set(user);
    return user;
  }

  /** Client portal: confirms the email from the sign-up link and signs the customer in. */
  async confirmEmail(email: string, token: string): Promise<CurrentUser> {
    const user = await firstValueFrom(
      this.http.post<CurrentUser>('/api/portal/confirm-email', { email, token }),
    );
    this.user.set(user);
    return user;
  }

  /** Signs in by accepting a staff invitation (sets the first password). */
  async acceptInvitation(email: string, token: string, password: string): Promise<CurrentUser> {
    const user = await firstValueFrom(
      this.http.post<CurrentUser>('/api/auth/accept-invite', { email, token, password }),
    );
    this.user.set(user);
    return user;
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.http.post<void>('/api/auth/logout', {}));
    } finally {
      this.user.set(null);
    }
  }

  /** Used by the 401 interceptor when the session expires. */
  clearSession(): void {
    this.user.set(null);
  }

  hasAnyRole(...roles: Role[]): boolean {
    const current = this.user();
    return current !== null && current.roles.some((r) => roles.includes(r));
  }
}
