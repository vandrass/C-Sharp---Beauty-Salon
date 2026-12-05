import { expect, test } from '@playwright/test';
import { signIn } from './helpers';

test('dashboard shows today and the owner sees money figures', async ({ page }) => {
  await signIn(page);
  await expect(page.getByText('Appointments today', { exact: true })).toBeVisible();
  await expect(page.getByText('Next up', { exact: true })).toBeVisible();
  await expect(page.getByText('Revenue today', { exact: true })).toBeVisible();
});

test('reports: change the period, switch to the table and export to Excel', async ({ page }) => {
  await signIn(page);
  await page
    .getByRole('navigation', { name: 'Main navigation' })
    .getByRole('link', { name: 'Reports', exact: true })
    .click();
  await expect(page.getByRole('heading', { name: 'Revenue per day' })).toBeVisible();

  await page.getByRole('radio', { name: 'Month' }).click();
  await expect(page.getByRole('heading', { name: 'Revenue per month' })).toBeVisible();

  await page.getByRole('button', { name: 'Show table' }).click();
  await expect(page.getByRole('columnheader', { name: 'Month' })).toBeVisible();

  await page.getByRole('button', { name: 'Export' }).click();
  const [download] = await Promise.all([
    page.waitForEvent('download'),
    page.getByRole('menuitem', { name: 'Excel (.xlsx)' }).click(),
  ]);
  expect(download.suggestedFilename()).toMatch(/^revenue-.*\.xlsx$/);
});
