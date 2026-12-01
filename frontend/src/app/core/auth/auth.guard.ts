import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Redirects anonymous users to the login page, remembering where they wanted to go. */
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (auth.isAuthenticated()) {
    return true;
  }
  return inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

/** Keeps signed-in users away from the login page. */
export const anonymousGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? inject(Router).createUrlTree([auth.home()]) : true;
};

/** The back office is for staff only; a customer who lands there goes to their appointments. */
export const staffGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isCustomer() ? inject(Router).createUrlTree([auth.home()]) : true;
};

/** Client-portal pages that need a signed-in customer (staff are sent back to the back office). */
export const customerGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (!auth.isAuthenticated()) {
    return inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }
  return auth.isCustomer() ? true : inject(Router).createUrlTree(['/']);
};
