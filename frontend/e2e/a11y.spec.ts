import AxeBuilder from '@axe-core/playwright';
import { Page, expect, test } from '@playwright/test';
import { signIn } from './helpers';

/** WCAG 2.2 A/AA checks with axe-core (backlog E9-4). Anything found is a bug to fix, not a test to relax. */
async function audit(page: Page) {
  const results = await new AxeBuilder({ page })
    .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
    .analyze();
  const summary = results.violations.map(
    (v) =>
      `${v.id} (${v.impact}): ${v.nodes.length}× ${v.nodes[0]?.target.join(' ')} ${v.nodes[0]?.html.slice(0, 160)} @ ${page.url()}`,
  );
  expect(summary, summary.join('\n')).toEqual([]);
}

for (const scheme of ['light', 'dark'] as const) {
  test.describe(`accessibility, ${scheme} mode`, () => {
    test.use({ colorScheme: scheme });

    test('public pages: booking, sign in, sign up', async ({ page }) => {
      await page.goto('/book');
      await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
      await page.getByRole('button', { name: /Classic manicure/ }).click();
      await page.locator('.day').nth(2).click();
      await page.waitForTimeout(500);
      await audit(page);

      await page.goto('/login');
      await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
      await audit(page);

      await page.goto('/sign-up');
      await expect(page.getByRole('button', { name: 'Create account' })).toBeVisible();
      await audit(page);
    });

    test('back office: dashboard, calendar, customers, billing', async ({ page }) => {
      await signIn(page);
      for (const path of ['/', '/calendar', '/customers', '/billing', '/reports']) {
        await page.goto(path);
        await page.waitForLoadState('networkidle');
        await audit(page);
      }
    });
  });
}
