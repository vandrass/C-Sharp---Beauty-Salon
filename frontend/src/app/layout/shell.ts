import { BreakpointObserver } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, computed, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDialog } from '@angular/material/dialog';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatToolbarModule } from '@angular/material/toolbar';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';
import { ChangePasswordDialog } from '../features/account/change-password-dialog';

interface NavItem {
  label: string;
  icon: string;
  link: string;
  /** Shown as "soon" until the feature ships, so the roadmap is visible in the app. */
  comingSoon?: boolean;
  /** Hidden when false (e.g. pages the role can't use). */
  visible?: boolean;
}

/**
 * App shell. Responsive:
 * - desktop (≥ 1024px): permanent side navigation
 * - tablet / phone: navigation slides over the content from a menu button
 */
@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatSidenavModule,
    MatToolbarModule,
    MatListModule,
    MatIconModule,
    MatButtonModule,
    MatMenuModule,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Shell {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly sidenav = viewChild.required(MatSidenav);

  readonly isDesktop = toSignal(
    inject(BreakpointObserver)
      .observe('(min-width: 1024px)')
      .pipe(map((state) => state.matches)),
    { initialValue: true },
  );

  readonly user = this.auth.currentUser;
  readonly initials = computed(() =>
    (this.user()?.displayName ?? '?')
      .split(' ')
      .map((part) => part[0])
      .join('')
      .slice(0, 2)
      .toUpperCase(),
  );

  readonly nav = computed<NavItem[]>(() =>
    [
      { label: 'Dashboard', icon: 'dashboard', link: '/' },
      { label: 'My day', icon: 'today', link: '/my-day', visible: this.auth.hasMyDay() },
      { label: 'Calendar', icon: 'calendar_month', link: '/calendar' },
      { label: 'Customers', icon: 'groups', link: '/customers' },
      { label: 'Staff', icon: 'badge', link: '/staff' },
      { label: 'Services', icon: 'spa', link: '/services' },
      { label: 'Billing', icon: 'receipt_long', link: '/billing' },
      {
        label: 'Reports',
        icon: 'bar_chart',
        link: '/reports',
        visible: this.auth.canViewReports(),
      },
    ].filter((item) => item.visible !== false),
  );

  readonly settingsNav: NavItem = { label: 'Settings', icon: 'settings', link: '/settings' };
  readonly canManageSettings = this.auth.canManageSettings;

  closeOnMobile(): void {
    if (!this.isDesktop()) {
      void this.sidenav().close();
    }
  }

  changePassword(): void {
    this.dialog
      .open(ChangePasswordDialog, { width: '440px', maxWidth: '95vw' })
      .afterClosed()
      .subscribe(
        (changed) =>
          changed && this.snackBar.open('Password changed', undefined, { duration: 3000 }),
      );
  }

  async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/login']);
  }
}
