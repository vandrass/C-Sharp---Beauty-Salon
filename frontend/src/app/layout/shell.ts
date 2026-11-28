import { BreakpointObserver } from '@angular/cdk/layout';
import { ChangeDetectionStrategy, Component, computed, inject, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatSidenav, MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../core/auth/auth.service';

interface NavItem {
  label: string;
  icon: string;
  link: string;
  /** Shown as "soon" until the feature ships, so the roadmap is visible in the app. */
  comingSoon?: boolean;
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

  readonly nav: NavItem[] = [
    { label: 'Dashboard', icon: 'dashboard', link: '/' },
    { label: 'Calendar', icon: 'calendar_month', link: '/calendar', comingSoon: true },
    { label: 'Customers', icon: 'groups', link: '/customers', comingSoon: true },
    { label: 'Staff', icon: 'badge', link: '/staff', comingSoon: true },
    { label: 'Services', icon: 'spa', link: '/services' },
    { label: 'Billing', icon: 'receipt_long', link: '/billing', comingSoon: true },
    { label: 'Reports', icon: 'bar_chart', link: '/reports', comingSoon: true },
  ];

  closeOnMobile(): void {
    if (!this.isDesktop()) {
      void this.sidenav().close();
    }
  }

  async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/login']);
  }
}
