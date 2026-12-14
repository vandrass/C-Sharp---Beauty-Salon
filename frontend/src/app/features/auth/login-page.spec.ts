import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { LoginPage } from './login-page';

describe('LoginPage', () => {
  async function setup(returnUrl?: string) {
    TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(LoginPage);
    if (returnUrl !== undefined) {
      fixture.componentRef.setInput('returnUrl', returnUrl);
    }
    await fixture.whenStable();
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    return {
      page: fixture.componentInstance,
      http: TestBed.inject(HttpTestingController),
      navigate,
      fixture,
    };
  }

  it('does not call the API when the form is invalid', async () => {
    const { page, http } = await setup();
    await page.submit();
    http.expectNone('/api/auth/login');
    expect(page.form.touched).toBe(true);
  });

  it('shows the server message when sign-in fails', async () => {
    const { page, http } = await setup();
    page.form.setValue({ email: 'owner@salon.local', password: 'wrong', rememberMe: false });

    const submitting = page.submit();
    http
      .expectOne('/api/auth/login')
      .flush({ detail: 'Invalid email or password.' }, { status: 401, statusText: 'Unauthorized' });
    await submitting;

    expect(page.error()).toBe('Invalid email or password.');
  });

  it('ignores absolute return URLs (open redirect)', async () => {
    const { page, http, navigate } = await setup('//evil.example.com');
    page.form.setValue({ email: 'owner@salon.local', password: 'right', rememberMe: false });

    const submitting = page.submit();
    http.expectOne('/api/auth/login').flush({
      id: '1',
      email: 'owner@salon.local',
      displayName: 'O',
      roles: ['Owner'],
      language: 'en',
    });
    await submitting;

    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('returns to the requested page after sign-in', async () => {
    const { page, http, navigate } = await setup('/services');
    page.form.setValue({ email: 'owner@salon.local', password: 'right', rememberMe: false });

    const submitting = page.submit();
    http.expectOne('/api/auth/login').flush({
      id: '1',
      email: 'owner@salon.local',
      displayName: 'O',
      roles: ['Owner'],
      language: 'en',
    });
    await submitting;

    expect(navigate).toHaveBeenCalledWith('/services');
  });
});
