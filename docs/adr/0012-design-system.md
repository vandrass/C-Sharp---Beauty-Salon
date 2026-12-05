# 0012. Design system "soft & elegant", self-hosted fonts, living style guide

- Status: accepted
- Date: 2026-12-05

## Context
The owner chose a "soft & elegant" look for the client portal and the back office: warm cream, a deep plum accent,
serif headings. Customers and staff use phones. The app will be translated into Hebrew (right to left) and Russian
(Sprint 9b), so fonts must cover Latin, Cyrillic and Hebrew. The old setup loaded Roboto and icons from Google
Fonts, which sends every visitor's IP address to Google.

## Decision
- **Colour:** Material 3 palettes generated from brand colours: plum `#7A2E5A`, rose-gold `#A86B4E`, warm grey
  `#7D7470` (`src/_theme-colors.scss`, `ng generate @angular/material:theme-color`).
  - Pages use **colour roles** (`--mat-sys-primary`, `…-container`), never hex values, so dark mode and the high
    contrast palette (`prefers-contrast: more`) apply everywhere.
  - Material has no "success" role, so it is a token (`--salon-success`, `--salon-success-container`) with light
    and dark values.
- **Type:**
  - Headings use Playfair Display, with Frank Ruhl Libre for Hebrew.
  - Text uses Inter, with Noto Sans Hebrew for Hebrew.
  - Figures use the text face with tabular digits: the serif's old-style numerals are hard to scan in money
    columns.
- **Fonts and icons are self-hosted** from npm (`@fontsource-variable/*`, OFL; `material-symbols`, Apache 2.0).
  No requests go to Google.
- **Tokens** live in `styles.scss`: spacing `--salon-space-1…6`, radius `--salon-radius-sm/md/lg`, a soft shadow,
  cream, and the display font. Shared helpers keep page-specific class names (lesson of Sprint 4/8: global
  `.actions` clashed).
- **Living style guide at `/styleguide`** (staff only) instead of Storybook: it renders the real components with the
  real theme, needs no second toolchain, and can't drift. This changes how backlog E9-1 is delivered.
- **Accessibility is tested, not just reviewed:**
  - an axe-core Playwright spec (`e2e/a11y.spec.ts`) checks WCAG 2.2 A/AA on public and back-office pages in
    light and dark mode, and fails the build on any violation;
  - keyboard focus is always visible.
- **Calendar density:** comfortable (1.2 px/min) or compact (0.8 px/min), remembered per device.

## Consequences
- New pages follow the style guide. A new colour need is met by a token in `styles.scss`, not a hex value in a
  component.
- Any axe violation fails CI. Fixes so far:
  - chart bars got a role;
  - "label in name" for the account button;
  - a labelled group role for calendar columns;
  - dark-mode contrast of the "Paid" pill.
- Hebrew uses the fallback fonts in the same stacks; right-to-left layout comes in Sprint 9b.
