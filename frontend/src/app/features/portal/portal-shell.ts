import { LanguagePicker } from '../../core/i18n/language-picker';
import { TranslatePipe } from '../../core/i18n/i18n';
import { AsyncPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatToolbarModule } from '@angular/material/toolbar';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { PortalApi } from './portal-api';

/** Client-portal layout: a light top bar and a single centred column, made for phones first (Epic E8). */
@Component({
  selector: 'app-portal-shell',
  imports: [
    TranslatePipe,
    LanguagePicker,
    AsyncPipe,
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
  ],
  template: `
    <mat-toolbar class="portal-bar">
      <a routerLink="/book" class="portal-brand">
        <mat-icon aria-hidden="true">spa</mat-icon>
        <span>{{ (salon$ | async)?.name ?? ('app.name' | t) }}</span>
      </a>
      <span class="portal-spacer"></span>
      <nav class="portal-nav" [attr.aria-label]="'portal.nav' | t">
        <a mat-button routerLink="/book" routerLinkActive="portal-nav--active">{{
          'portal.book' | t
        }}</a>
        @if (auth.isCustomer()) {
          <a mat-button routerLink="/my/appointments" routerLinkActive="portal-nav--active">{{
            'portal.myAppointments' | t
          }}</a>
          <button
            mat-icon-button
            [matMenuTriggerFor]="account"
            [attr.aria-label]="'account.menu' | t"
          >
            <mat-icon>account_circle</mat-icon>
          </button>
          <mat-menu #account="matMenu" xPosition="before">
            <div class="portal-menu-name" mat-menu-item disabled>
              {{ auth.currentUser()?.displayName }}
            </div>
            <a mat-menu-item routerLink="/my/profile"
              ><mat-icon>person</mat-icon>{{ 'portal.myProfile' | t }}</a
            >
            <button mat-menu-item (click)="logout()">
              <mat-icon>logout</mat-icon>{{ 'account.signOut' | t }}
            </button>
          </mat-menu>
        } @else if (!auth.isAuthenticated()) {
          <a mat-button routerLink="/login" [queryParams]="{ returnUrl: router.url }">{{
            'auth.signIn' | t
          }}</a>
        } @else {
          <a mat-button routerLink="/">{{ 'portal.backOffice' | t }}</a>
        }
      </nav>
      <app-language-picker />
    </mat-toolbar>
    <main class="portal-main">
      <router-outlet />
    </main>
  `,
  styles: `
    :host {
      display: block;
      min-height: 100dvh;
      background: var(--mat-sys-surface);
    }
    .portal-bar {
      position: sticky;
      inset-block-start: 0;
      z-index: 3;
      background: var(--mat-sys-surface);
      border-block-end: 1px solid var(--mat-sys-outline-variant);
      gap: 4px;
    }
    .portal-brand {
      display: flex;
      flex-direction: row;
      align-items: center;
      gap: 8px;
      color: var(--mat-sys-primary);
      text-decoration: none;
      font: var(--mat-sys-title-large);
      font-family: var(--salon-font-display);
      min-width: 0;
      span {
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }
    }
    .portal-spacer {
      flex: 1;
    }
    .portal-nav {
      display: flex;
      flex-direction: row;
      align-items: center;
    }
    .portal-nav--active {
      background: var(--mat-sys-secondary-container);
    }
    .portal-main {
      max-width: 820px;
      margin-inline: auto;
      padding: 16px 16px 48px;
    }
    @media (max-width: 599px) {
      .portal-bar {
        padding-inline: 8px;
      }
      .portal-nav a[mat-button] {
        padding-inline: 8px;
        min-width: 0;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PortalShell {
  readonly auth = inject(AuthService);
  readonly router = inject(Router);
  readonly salon$ = inject(PortalApi).salon$;

  async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/book']);
  }
}
