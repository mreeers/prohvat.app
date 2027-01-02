import { test, expect } from '@playwright/test';
import { loginAsAlex, deleteRideBestEffort, getBaseUrl } from './helpers';

test.describe('Quick Ride', () => {
  test('new categories API + quick ride modal works on 390x844 and creates ride', async ({
    page,
    request,
  }) => {
    let rideId = '';
    try {
      const categoriesResponse = await request.get(`${getBaseUrl()}/api/vehicles/categories`);
      expect(categoriesResponse.ok(), 'categories API status').toBeTruthy();
      const categories = await categoriesResponse.json();
      const categoryNames = (categories as any[]).map((c) => String(c.name ?? c.Name ?? ''));
      for (const expected of ['Сноуборд', 'Горные лыжи', 'Велосипед (MTB / Гравий)', 'Ролики']) {
        expect(categoryNames, `category ${expected}`).toContain(expected);
      }

      await page.setViewportSize({ width: 390, height: 844 });
      await loginAsAlex(page);
      await page.goto('/');

      const quickButton = page.locator('button[title="Быстрый выезд"]');
      await expect(quickButton).toBeVisible({ timeout: 15000 });
      await quickButton.click();

      const modal = page.locator('[data-testid="quick-ride-modal"]');
      await expect(modal).toBeVisible({ timeout: 10000 });
      await expect(modal.locator('h3')).toContainText('Быстрый выезд');
      await expect(modal).toContainText('1. Точка сбора');
      await expect(modal).toContainText('2. Когда старт');
      await expect(modal).toContainText('3. Формат выезда');
      for (const chip of ['Через 30 мин', 'Через 1 час', 'Через 2 часа', 'Сегодня 19:00', 'Лёгкая', 'Средняя', 'Сложная']) {
        await expect(modal.getByRole('button', { name: chip })).toBeVisible();
      }

      const scrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(scrollWidth, 'quick ride modal scrollWidth at 390x844').toBeLessThanOrEqual(390);

      const title = `E2E быстрый выезд ${Date.now()}`;
      await modal.getByRole('button', { name: 'Через 30 мин' }).click();
      await modal.getByRole('button', { name: 'Лёгкая' }).click();
      await modal.locator('.quick-title-input').fill(title);

      const createResponsePromise = page.waitForResponse(
        (resp) =>
          /\/api\/rides$/.test(new URL(resp.url()).pathname) &&
          resp.request().method() === 'POST'
      );
      await modal.getByRole('button', { name: /Создать выезд/ }).click();
      const createResponse = await createResponsePromise;
      expect(createResponse.status(), 'quick ride POST status').toBe(200);
      const createData = await createResponse.json();
      rideId = createData.id || createData.Id;
      expect(rideId, 'created quick ride id').toBeTruthy();

      await expect(modal).not.toBeVisible({ timeout: 10000 });
      const detailModal = page.locator('.modal-content');
      await expect(detailModal).toBeVisible({ timeout: 15000 });
      await expect(detailModal.locator('.modal-header h2')).toContainText(title, {
        timeout: 10000,
      });
      const settings = await page.evaluate(() => document.documentElement.scrollWidth);
      expect(settings).toBeLessThanOrEqual(390);
    } finally {
      await deleteRideBestEffort(rideId, page, request);
    }
  });
});
