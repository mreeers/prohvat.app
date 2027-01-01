import { test, expect } from '@playwright/test';
import { loginAsAlex, cleanupLookingForCompany } from './helpers';

test.describe('Looking for company + XSS protection', () => {
  test('XSS payload in company note is rendered safely and status can be turned off', async ({
    page,
    request,
  }) => {
    const xssPayload = '<img src=x onerror="window.__xss=1">';
    try {
      await loginAsAlex(page);

      await page.goto('/settings');
      const companyCard = page
        .locator('.settings-card')
        .filter({ has: page.locator('h3', { hasText: 'Ищу компанию на покатушку' }) });
      await expect(companyCard).toBeVisible({ timeout: 10000 });

      const checkbox = companyCard.locator('label.toggle-row input[type="checkbox"]');
      const noteInput = companyCard.locator('input.input-glass');
      if (!(await checkbox.isChecked())) {
        await checkbox.check();
      }

      await noteInput.fill(xssPayload);
      await companyCard.getByRole('button', { name: 'Обновить статус' }).click();
      await expect(companyCard.locator('.ok-text')).toContainText('Статус обновлён', {
        timeout: 10000,
      });

      await page.waitForTimeout(400);
      expect(await page.evaluate(() => (window as any).__xss)).toBeUndefined();

      // Also verify on the public map route that the payload didn't execute there.
      await page.goto('/');
      await page.waitForTimeout(800);
      expect(await page.evaluate(() => (window as any).__xss)).toBeUndefined();

      // Turn the status off via UI.
      await page.goto('/settings');
      const companyCardOff = page
        .locator('.settings-card')
        .filter({ has: page.locator('h3', { hasText: 'Ищу компанию на покатушку' }) });
      await expect(companyCardOff).toBeVisible({ timeout: 10000 });
      const checkboxOff = companyCardOff.locator('label.toggle-row input[type="checkbox"]');
      if (await checkboxOff.isChecked()) {
        await checkboxOff.uncheck();
      }
      await companyCardOff.locator('input.input-glass').fill('');
      await companyCardOff.getByRole('button', { name: 'Обновить статус' }).click();
      await expect(companyCardOff.locator('.ok-text')).toContainText('Статус обновлён', {
        timeout: 10000,
      });

      expect(await page.evaluate(() => (window as any).__xss)).toBeUndefined();

      // SettingsView on mobile 390×844: linked login methods card is visible without horizontal overflow.
      await page.setViewportSize({ width: 390, height: 844 });
      await page.waitForTimeout(200);
      await expect(
        page.locator('h3', { hasText: 'Способы входа и привязка аккаунтов' })
      ).toBeVisible({ timeout: 10000 });
      const settingsScrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(settingsScrollWidth, 'SettingsView scrollWidth at 390x844').toBeLessThanOrEqual(390);
    } finally {
      await cleanupLookingForCompany(page, request);
    }
  });
});
