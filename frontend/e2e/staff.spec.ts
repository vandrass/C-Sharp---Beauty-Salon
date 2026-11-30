import { expect, test } from '@playwright/test';
import { signIn, unique } from './helpers';

test('add a staff member, set hours and invite them', async ({ page }) => {
  const lastName = `E2E${unique()}`;
  await signIn(page);
  await page.goto('/staff');
  await page.getByRole('button', { name: /New staff member/ }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('First name').fill('Robin');
  await dialog.getByLabel('Last name').fill(lastName);
  await dialog.getByRole('button', { name: 'Save' }).click();

  await expect(page.getByRole('heading', { name: `Robin ${lastName}` })).toBeVisible();
  await page.locator('.day', { hasText: 'Sunday' }).getByRole('switch').click();
  await page.getByRole('button', { name: 'Save hours' }).click();
  await expect(page.getByText(/8 h per week/)).toBeVisible();

  await page.getByRole('tab', { name: 'Login access' }).click();
  await page.getByLabel('Email').fill(`robin.${lastName.toLowerCase()}@example.com`);
  await page.getByRole('button', { name: /Send invitation/ }).click();
  await expect(page.getByText(/Invitation sent to/).first()).toBeVisible();
});
