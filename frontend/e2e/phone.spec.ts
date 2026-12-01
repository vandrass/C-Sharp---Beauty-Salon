import { Page, expect, test } from '@playwright/test';
import { signIn } from './helpers';

/** Regression guard: buttons must not be squeezed off-screen on phones (happened twice before). */
async function expectInsideViewport(page: Page, name: RegExp) {
  const box = await page.getByRole('button', { name }).first().boundingBox();
  const width = page.viewportSize()!.width;
  expect(box).not.toBeNull();
  expect(box!.x).toBeGreaterThanOrEqual(0);
  expect(box!.x + box!.width).toBeLessThanOrEqual(width);
}

test('phone layout: navigation, calendar staff picker and dialogs fit the screen', async ({
  page,
}) => {
  await signIn(page);

  await page.getByRole('button', { name: 'Open navigation' }).click();
  await page
    .getByRole('navigation', { name: 'Main navigation' })
    .getByRole('link', { name: 'Calendar', exact: true })
    .click();
  await expect(page.locator('.staff-picker')).toBeVisible(); // one staff member at a time
  await expectInsideViewport(page, /New appointment/);

  await page.goto('/customers');
  await expect(page.locator('ul.cards')).toBeVisible(); // cards instead of a table
  await page.getByRole('button', { name: /New customer/ }).click();
  await expectInsideViewport(page, /^Save$/);
});
