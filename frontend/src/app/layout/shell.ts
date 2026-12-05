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
import { I18n, Key, TranslatePipe } from '../core/i18n/i18n';
import { LanguagePicker } from '../core/i18n/language-picker';

interface NavItem {
  label: Key;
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
    TranslatePipe,
    LanguagePicker,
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

  private readonly i18n = inject(I18n);
  readonly user = this.auth.currentUser;
  readonly initials = computed(() =>
    (this.user()?.displayName ?? '?')
      .split(' ')
      .map((part) => part[0])
      .join('')
      .slice(0, 2)
      .toUpperCase(),
  );

  readonly roleNames = computed(() =>
    (this.user()?.roles ?? []).map((r) => this.i18n.t(`roles.${r}`)).join(', '),
  );

  readonly nav = computed<NavItem[]>(() =>
    (
      [
        { label: 'nav.dashboard', icon: 'dashboard', link: '/' },
        { label: 'nav.myDay', icon: 'today', link: '/my-day', visible: this.auth.hasMyDay() },
        { label: 'nav.calendar', icon: 'calendar_month', link: '/calendar' },
        { label: 'nav.customers', icon: 'groups', link: '/customers' },
        { label: 'nav.staff', icon: 'badge', link: '/staff' },
        { label: 'nav.services', icon: 'spa', link: '/services' },
        { label: 'nav.billing', icon: 'receipt_long', link: '/billing' },
        {
          label: 'nav.reports',
          icon: 'bar_chart',
          link: '/reports',
          visible: this.auth.canViewReports(),
        },
      ] satisfies (NavItem & { visible?: boolean })[]
    ).filter((item) => item.visible !== false),
  );

  readonly settingsNav: NavItem = { label: 'nav.settings', icon: 'settings', link: '/settings' };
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
          changed &&
          this.snackBar.open(this.i18n.t('account.passwordChanged'), undefined, { duration: 3000 }),
      );
  }

  async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/login']);
  }
}
