import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CurrentUser } from './auth.models';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;

  const owner: CurrentUser = {
    id: '1',
    email: 'owner@salon.local',
    displayName: 'Owner',
    roles: ['Owner'],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('restores the session from /api/auth/me', async () => {
    const restoring = service.restoreSession();
    http.expectOne('/api/auth/me').flush(owner);
    await restoring;

    expect(service.isAuthenticated()).toBe(true);
    expect(service.canManageCatalog()).toBe(true);
  });

  it('treats a 401 from /me as signed out', async () => {
    const restoring = service.restoreSession();
    http.expectOne('/api/auth/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    await restoring;

    expect(service.isAuthenticated()).toBe(false);
  });

  it('receptionists cannot manage the catalog', async () => {
    const login = service.login({ email: 'desk@salon.local', password: 'x', rememberMe: false });
    http.expectOne('/api/auth/login').flush({ ...owner, roles: ['Receptionist'] });
    await login;

    expect(service.canManageCatalog()).toBe(false);
    expect(service.hasAnyRole('Receptionist')).toBe(true);
  });

  it('clears the user on logout even if the request fails', async () => {
    const login = service.login({ email: owner.email, password: 'x', rememberMe: false });
    http.expectOne('/api/auth/login').flush(owner);
    await login;

    const logout = service.logout();
    http.expectOne('/api/auth/logout').flush(null, { status: 500, statusText: 'Error' });
    await expect(logout).rejects.toBeTruthy();

    expect(service.isAuthenticated()).toBe(false);
  });
});
