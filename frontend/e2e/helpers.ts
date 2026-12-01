import { Page, expect } from '@playwright/test';

export const OWNER = { email: 'owner@salon.local', password: 'ChangeMe-Dev-123' };

export async function signIn(page: Page, user = OWNER): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(user.email);
  await page.getByLabel('Password', { exact: true }).fill(user.password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(
    page.getByRole('heading', { name: /^Good (morning|afternoon|evening)/ }),
  ).toBeVisible();
}

/** A weekday (Sunday–Thursday: demo staff work then) at least 3 weeks ahead, varied per run. */
export function futureWorkday(): string {
  const d = new Date();
  d.setDate(d.getDate() + 21 + Math.floor(Math.random() * 60));
  while (d.getDay() === 5 || d.getDay() === 6) d.setDate(d.getDate() + 1);
  return d.toISOString().slice(0, 10);
}

export const unique = () => Math.random().toString(36).slice(2, 8);
