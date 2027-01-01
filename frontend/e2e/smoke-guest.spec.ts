import { test, expect } from '@playwright/test';

const PUBLIC_ROUTES = [
  '/',
  '/privacy',
  '/download',
  '/auth/login',
  '/auth/register',
  '/auth/forgot-password',
];

test.describe('Guest smoke', () => {
  for (const route of PUBLIC_ROUTES) {
    test(`guest page ${route}: HTTP 200, no uncaught errors, no horizontal overflow`, async ({ page }) => {
      const pageErrors: string[] = [];
      page.on('pageerror', (error) => pageErrors.push(error.message));

      await page.setViewportSize({ width: 390, height: 844 });
      const response = await page.goto(route, { waitUntil: 'domcontentloaded' });
      expect(response, `navigation response for ${route}`).not.toBeNull();
      expect(response!.status(), `HTTP status for ${route}`).toBe(200);

      await page.waitForTimeout(800);
      const scrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(scrollWidth, `documentElement.scrollWidth for ${route}`).toBeLessThanOrEqual(390);
      expect(pageErrors, `uncaught page errors for ${route}`).toEqual([]);
    });
  }
});
