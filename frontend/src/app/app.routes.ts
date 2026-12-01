import { Routes } from '@angular/router';
import { anonymousGuard, authGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [anonymousGuard],
    title: 'Sign in · Beauty Salon',
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'forgot-password',
    canActivate: [anonymousGuard],
    title: 'Forgot password · Beauty Salon',
    loadComponent: () =>
      import('./features/auth/forgot-password-page').then((m) => m.ForgotPasswordPage),
  },
  {
    path: 'reset-password',
    title: 'Reset password · Beauty Salon',
    data: { mode: 'reset' },
    loadComponent: () => import('./features/auth/set-password-page').then((m) => m.SetPasswordPage),
  },
  {
    path: 'accept-invite',
    title: 'Accept invitation · Beauty Salon',
    data: { mode: 'invite' },
    loadComponent: () => import('./features/auth/set-password-page').then((m) => m.SetPasswordPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      {
        path: '',
        title: 'Dashboard · Beauty Salon',
        loadComponent: () =>
          import('./features/dashboard/dashboard-page').then((m) => m.DashboardPage),
      },
      {
        path: 'my-day',
        title: 'My day · Beauty Salon',
        loadComponent: () => import('./features/my-day/my-day-page').then((m) => m.MyDayPage),
      },
      {
        path: 'reports',
        title: 'Reports · Beauty Salon',
        loadComponent: () => import('./features/reports/reports-page').then((m) => m.ReportsPage),
      },
      {
        path: 'calendar',
        title: 'Calendar · Beauty Salon',
        loadComponent: () =>
          import('./features/calendar/calendar-page').then((m) => m.CalendarPage),
      },
      {
        path: 'customers',
        title: 'Customers · Beauty Salon',
        loadComponent: () =>
          import('./features/customers/customers-page').then((m) => m.CustomersPage),
      },
      {
        path: 'staff',
        title: 'Staff · Beauty Salon',
        loadComponent: () => import('./features/staff/staff-page').then((m) => m.StaffPage),
      },
      {
        path: 'staff/:id',
        title: 'Staff member · Beauty Salon',
        loadComponent: () =>
          import('./features/staff/staff-detail-page').then((m) => m.StaffDetailPage),
      },
      {
        path: 'billing',
        title: 'Billing · Beauty Salon',
        loadComponent: () => import('./features/billing/billing-page').then((m) => m.BillingPage),
      },
      {
        path: 'billing/:id',
        title: 'Invoice · Beauty Salon',
        loadComponent: () => import('./features/billing/invoice-page').then((m) => m.InvoicePage),
      },
      {
        path: 'settings',
        title: 'Settings · Beauty Salon',
        loadComponent: () =>
          import('./features/settings/settings-page').then((m) => m.SettingsPage),
      },
      {
        path: 'services',
        title: 'Services · Beauty Salon',
        loadComponent: () =>
          import('./features/services/services-page').then((m) => m.ServicesPage),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
