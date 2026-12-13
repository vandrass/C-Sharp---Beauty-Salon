import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end tests against a running app (API serving the built SPA), e.g.
 *   docker compose --profile app up -d   → E2E_BASE_URL=http://localhost:8080
 *   or `dotnet run` with the SPA copied to wwwroot → http://localhost:5065 (default)
 * They need the development/staging demo data (Seed:DemoData=true).
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  retries: process.env['CI'] ? 1 : 0,
  reporter: process.env['CI'] ? [['github'], ['html', { open: 'never' }]] : 'list',
  timeout: 60_000,
  use: {
    baseURL: process.env['E2E_BASE_URL'] ?? 'http://localhost:5065',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    // The salon's time zone (demo data), so "today" in the browser is the salon's today, also around midnight UTC.
    timezoneId: 'Asia/Jerusalem',
  },
  projects: [
    {
      name: 'desktop',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
      testIgnore: /phone\.spec/,
    },
    { name: 'phone', use: { ...devices['Pixel 7'] }, testMatch: /phone\.spec/ },
  ],
});
