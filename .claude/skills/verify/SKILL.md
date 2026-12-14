---
name: verify
description: Run the same quality gates as CI (format, build, tests, lint) and check UI changes in a real browser at desktop and phone width. Use before every commit/PR and whenever asked to verify, test or check a change.
---

# Verify a change

## 1. Quality gates (same as `.github/workflows/ci.yml`)
```bash
dotnet format --verify-no-changes     # fix with: dotnet format
dotnet build -c Release               # warnings are errors
dotnet test -c Release                # Docker (Testcontainers) or TEST_DATABASE_URL, see CLAUDE.md
cd frontend
npm run lint                          # angular-eslint, incl. template accessibility rules
npm run format:check                  # fix with: npm run format
npm test                              # Vitest
npx ng build --configuration production
```
Report failures with their output. Never skip, disable or weaken a test to get green.

## 2. Browser check (any UI change)
Start the app production-like (see `run-app`, build the SPA into `wwwroot`). Then drive it with Playwright
(preinstalled in cloud sessions: `require('playwright')`; elsewhere `npx playwright install chromium`):
```js
const { chromium, devices } = require('playwright');
(async () => {
  const browser = await chromium.launch();
  // English at both widths, plus Hebrew (right to left) on a phone: RTL bugs hide from type checks (ADR 0013).
  for (const [name, opts, lang] of [
    ['desktop', { viewport: { width: 1440, height: 900 } }, 'en'],
    ['phone', devices['iPhone 13'], 'en'],
    ['phone-he', devices['iPhone 13'], 'he'],
  ]) {
    const context = await browser.newContext(opts);
    await context.addInitScript((l) => localStorage.setItem('lang', l), lang);
    const page = await context.newPage();
    page.on('pageerror', e => console.log(name, 'pageerror', e.message));
    // "Refused to …" = blocked by the Content-Security-Policy (ADR 0014).
    page.on('console', m => /Refused to/.test(m.text()) && console.log(name, 'CSP', m.text()));
    // Sign in through the API so the script works in every language.
    await page.request.post('http://localhost:5065/api/auth/login',
      { data: { email: 'owner@salon.local', password: 'ChangeMe-Dev-123' } });
    await page.goto('http://localhost:5065/calendar');           // the page you changed
    await page.waitForTimeout(800);
    await page.screenshot({ path: `/tmp/${name}.png`, fullPage: true });
  }
  await browser.close();
})();
```
Look at every screenshot. Things that have broken before in this project:
- English text left in a Hebrew/Russian screen (a string not moved to `core/i18n/messages/en.ts`);
- right to left: physical CSS (`margin-left`, `left:`, `text-align: right`) instead of logical properties, an arrow
  icon without `.dir-icon`, a time range shown backwards (wrap it in `<bdi dir="ltr">`);
- dialog action buttons squeezed on phones;
- text clipped in short calendar blocks;
- global CSS losing to Material's specificity (borders, widths);
- an inline `mat-icon` pushing text out of line;
- a global class (`.actions`, `.num` in `styles.scss`) clashing with a page's own class of the same name: give page
  elements page-specific names (`invoice-actions`) and scope global helpers (`table.table .num`);
- a flex row inside `mat-card` stretching vertically (`mat-card` is a flex *column*): set `flex-direction: row`.

Accessibility: `e2e/a11y.spec.ts` runs axe-core (WCAG 2.2 AA) in light and dark mode; add new pages to it. Use colour
roles and `--salon-*` tokens (see `/styleguide`), never hex values, so dark mode and high contrast keep working.

End-to-end tests: `cd frontend && npm run e2e` (Playwright, desktop + phone) against a running app
(`E2E_BASE_URL`, default `http://localhost:5065`). CI runs them against the Docker image. Run the suite twice
locally: tests must pass on a database that already has data from earlier runs (only touch data the test created, and
wait for navigation before filling a form). If `@playwright/test` is newer than the browser preinstalled in a cloud
session, run the suite with a throw-away config that sets `launchOptions.executablePath: '/opt/pw-browsers/chromium'`
for each project (don't commit it; CI installs its own browser).

Also exercise the flow you changed (click, fill, save) and assert on the result, not just the screenshot.
Use data that is free in the demo set (e.g. a date a week ahead) so the script doesn't depend on seeded bookings.

## 3. Done means
All gates green, screenshots reviewed at both widths, and the docs touched by the change (backlog, sprint notes,
ADR) are updated.
