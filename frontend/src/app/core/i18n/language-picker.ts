import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { I18n, TranslatePipe } from './i18n';

/** Globe button with the three languages, each in its own script. Shown in every layout and on sign-in. */
@Component({
  selector: 'app-language-picker',
  imports: [MatButtonModule, MatIconModule, MatMenuModule, TranslatePipe],
  template: `
    <button mat-button [matMenuTriggerFor]="menu" class="lang-btn">
      <mat-icon aria-hidden="true">language</mat-icon>
      <span class="lang-name">{{ i18n.info.nativeName }}</span>
      <span class="visually-hidden">: {{ 'language.menu' | t }}</span>
    </button>
    <mat-menu #menu="matMenu" xPosition="before">
      @for (l of i18n.languages; track l.code) {
        <button
          mat-menu-item
          [attr.lang]="l.code"
          [attr.dir]="l.dir"
          (click)="i18n.use(l.code)"
          [attr.aria-current]="l.code === i18n.lang"
        >
          @if (l.code === i18n.lang) {
            <mat-icon>check</mat-icon>
          } @else {
            <mat-icon aria-hidden="true"></mat-icon>
          }
          {{ l.nativeName }}
        </button>
      }
    </mat-menu>
  `,
  styles: `
    .lang-btn {
      min-width: 0;
    }
    /* Phones: globe only, so the brand keeps its room; the name stays for screen readers and voice control. */
    @media (max-width: 599px) {
      .lang-btn {
        padding-inline: 8px;
      }
      .lang-name {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip-path: inset(50%);
        white-space: nowrap;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LanguagePicker {
  readonly i18n = inject(I18n);
}
