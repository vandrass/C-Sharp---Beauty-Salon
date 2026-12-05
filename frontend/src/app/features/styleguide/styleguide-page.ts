import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';

/**
 * Living style guide (backlog E9-1, ADR 0012): the design tokens and the real components, rendered with the app's
 * own theme, so it can't drift from what users see. Replaces a separate Storybook setup.
 */
@Component({
  selector: 'app-styleguide-page',
  imports: [
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSlideToggleModule,
  ],
  templateUrl: './styleguide-page.html',
  styleUrl: './styleguide-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StyleguidePage {
  readonly colours = [
    ['primary', 'on-primary', 'Plum: actions, links, selection'],
    ['primary-container', 'on-primary-container', 'Soft highlight: active nav, chips'],
    ['secondary-container', 'on-secondary-container', 'Notices, "legacy" and request pills'],
    ['tertiary-container', 'on-tertiary-container', 'Rose-gold accent, partial states'],
    ['surface', 'on-surface', 'Page background'],
    ['surface-container-lowest', 'on-surface', 'Raised cards'],
    ['error', 'on-error', 'Destructive actions, errors'],
  ] as const;

  readonly type = [
    ['display-small', 'Display: salon name on the booking page'],
    ['headline-small', 'Headline: page titles (serif)'],
    ['title-medium', 'Title: card and section titles'],
    ['body-large', 'Body large: lead text'],
    ['body-medium', 'Body: default text'],
    ['label-medium', 'Label: buttons, pills, hints'],
  ] as const;

  readonly spaces = [1, 2, 3, 4, 5, 6];
  readonly radii = ['sm', 'md', 'lg'];
}
