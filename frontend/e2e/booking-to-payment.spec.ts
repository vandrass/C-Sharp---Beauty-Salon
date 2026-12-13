import { expect, test } from '@playwright/test';
import { futureWorkday, signIn } from './helpers';

test('book an appointment, complete it, invoice it and take payment', async ({ page }) => {
  const day = futureWorkday();
  await signIn(page);
  await page.goto(`/calendar?date=${day}`);
  await expect(page.getByText('Live', { exact: true })).toBeVisible();

  // Book through the dialog: first free time with anyone qualified
  await page.getByRole('button', { name: /New appointment/ }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('combobox', { name: 'Customer' }).fill('Shira');
  await page.getByRole('option', { name: /Shira Goldberg/ }).click();
  await dialog.getByLabel('Service').click();
  await page.getByRole('option', { name: /Classic manicure/ }).click();
  await dialog.locator('mat-chip-option').first().click();
  // Read the booked time from the API, so we open this booking even if earlier runs left others on that day.
  const [response] = await Promise.all([
    page.waitForResponse(
      (r) => r.url().endsWith('/api/v1/appointments') && r.request().method() === 'POST',
    ),
    dialog.getByRole('button', { name: /^Book / }).click(),
  ]);
  const time = ((await response.json()) as { start: string }).start.slice(0, 5);
  await expect(dialog).toBeHidden();

  // Complete it and create the invoice
  await page
    .locator('.appt.appt--Booked', { hasText: 'Shira Goldberg' })
    .filter({ hasText: `${time}–` })
    .click();
  await page.getByRole('button', { name: 'Complete', exact: true }).click();
  await page.getByRole('button', { name: 'Create invoice' }).click();
  await expect(page).toHaveURL(/\/billing\//);
  await expect(page.getByRole('heading', { name: /Draft invoice/ })).toBeVisible();

  // Issue: gets a number
  await page.getByRole('button', { name: /Issue invoice/ }).click();
  await expect(page.getByRole('heading', { name: /Invoice \d{4}-\d{4}/ })).toBeVisible();

  // Pay in full
  await page.getByRole('button', { name: /Record payment/ }).click();
  await page
    .getByRole('dialog')
    .getByRole('button', { name: /^Record / })
    .click();
  await expect(page.locator('h1 .pill')).toHaveText('Paid');

  // The receipt PDF is available
  const href = await page.getByRole('link', { name: /PDF/ }).getAttribute('href');
  const pdf = await page.request.get(href!);
  expect(pdf.headers()['content-type']).toBe('application/pdf');
});
