import { test, expect } from '@playwright/test';
import { loginAsAlex } from './helpers';

test.describe('Quick Ride & new disciplines', () => {
  test('quick ride modal and 4 new disciplines in NewVehicleView at 390x844', async ({ page }) => {
    try {
      await page.setViewportSize({ width: 390, height: 844 });
      await loginAsAlex(page);

      // Quick Ride modal on mobile
      await page.goto('/');
      const quickButton = page.locator('button[title="Быстрый выезд"]');
      await expect(quickButton).toBeVisible({ timeout: 15000 });
      await quickButton.click();

      const quickModal = page.locator('[data-testid="quick-ride-modal"]');
      await expect(quickModal).toBeVisible({ timeout: 10000 });
      await expect(quickModal).toContainText('1. Точка сбора');
      await expect(quickModal).toContainText('2. Когда старт');
      await expect(quickModal).toContainText('3. Формат выезда');
      await expect(quickModal.getByRole('button', { name: 'Через 30 мин' })).toBeVisible();

      const mapScrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(mapScrollWidth, 'map with quick ride modal scrollWidth').toBeLessThanOrEqual(390);

      await quickModal.locator('.close-form-btn').click();
      await expect(quickModal).not.toBeVisible();

      // NewVehicleView: all 4 new disciplines and tuning presets on mobile
      await page.goto('/garage/new');
      await expect(page.getByRole('heading', { name: 'Добавить технику' })).toBeVisible({
        timeout: 10000,
      });

      const categorySelect = page.locator('form select').first();
      await expect
        .poll(async () => await categorySelect.locator('option').count(), { timeout: 10000 })
        .toBeGreaterThan(4);

      for (const discipline of ['Сноуборд', 'Горные лыжи', 'Велосипед (MTB / Гравий)', 'Ролики']) {
        await expect(
          categorySelect.locator('option', { hasText: discipline }),
          `NewVehicleView category option ${discipline}`
        ).toHaveCount(1);
      }

      await categorySelect.selectOption({ label: 'Сноуборд' });
      const configurator = page.locator('.tuning-configurator');
      await expect(configurator).toBeVisible({ timeout: 10000 });
      await expect(configurator).toContainText('Доска (бренд / ростовка)');
      await expect(configurator).toContainText('Жёсткость');

      const garageScrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(garageScrollWidth, 'NewVehicleView scrollWidth at 390x844').toBeLessThanOrEqual(390);
    } finally {
      const quickModal = page.locator('[data-testid="quick-ride-modal"]');
      if (await quickModal.isVisible().catch(() => false)) {
        await quickModal.locator('.close-form-btn').click().catch(() => {});
      }
    }
  });
});
