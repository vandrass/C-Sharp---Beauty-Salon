import { expect, test } from '@playwright/test';
import { signIn } from './helpers';

test('a visitor picks a service, a day and a time, and is asked to sign in to book', async ({
  page,
}) => {
  await page.goto('/book');
  await expect(page.getByRole('heading', { name: /^Book at/ })).toBeVisible();

  await page.getByRole('button', { name: /Classic manicure/ }).click();
  await expect(page.getByRole('button', { name: 'Change service' })).toBeVisible();

  // First day (after today) that still has a free time.
  let picked = false;
  for (let d = 1; d < 14 && !picked; d++) {
    await page.locator('.day').nth(d).click();
    await page.waitForTimeout(500);
    if ((await page.locator('.time').count()) > 0) {
      await page.locator('.time').first().click();
      picked = true;
    }
  }
  expect(picked).toBe(true);

  await expect(page.getByRole('region', { name: 'Your booking' })).toContainText(
    'Classic manicure',
  );
  await page.getByRole('button', { name: 'Sign in to book' }).click();
  await expect(page).toHaveURL(/\/login\?returnUrl=%2Fbook/);
  await expect(page.getByRole('link', { name: 'Create an account' })).toBeVisible();
});

test('staff signing in still land in the back office', async ({ page }) => {
  await signIn(page);
  await expect(page).toHaveURL(/\/$/);
  await expect(
    page
      .getByRole('navigation', { name: 'Main navigation' })
      .or(page.getByRole('button', { name: 'Open navigation' })),
  ).toBeVisible();
});
