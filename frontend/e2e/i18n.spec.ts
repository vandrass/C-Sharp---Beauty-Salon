import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';

/** Languages (E9-5, ADR 0013): Hebrew lays out right to left, and every language passes the same axe checks. */
test.describe('Hebrew, right to left', () => {
  test.beforeEach(async ({ page }) => {
    await page.addInitScript(() => localStorage.setItem('lang', 'he'));
  });

  test('public pages are in Hebrew, right to left, and accessible', async ({ page }) => {
    await page.goto('/login');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.locator('html')).toHaveAttribute('lang', 'he');
    await expect(page.getByRole('button', { name: 'כניסה' })).toBeVisible();

    await page.goto('/book');
    await page.getByRole('button', { name: /Classic manicure/ }).click();
    await page.locator('.day').nth(2).click();
    await page.waitForTimeout(500);
    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze();
    expect(results.violations.map((v) => `${v.id}: ${v.nodes[0]?.target.join(' ')}`)).toEqual([]);
  });
});

test('switching the language from the menu reloads the page in that language', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: /Change language/ }).click();
  await page.getByRole('menuitem', { name: 'Русский' }).click();
  await expect(page.getByRole('button', { name: 'Войти' })).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'ru');
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
});

test('a wrong password is explained in the chosen language', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('lang', 'ru'));
  await page.goto('/login');
  await page.getByLabel('Эл. почта').fill('nobody@example.com');
  await page.getByLabel('Пароль', { exact: false }).first().fill('Wrong-Pass-1');
  await page.getByRole('button', { name: 'Войти' }).click();
  await expect(page.getByRole('alert')).toHaveText('Неверная эл. почта или пароль.');
});
