import { test, expect } from '@playwright/test';
import { loginAsAlex, deleteRideBestEffort, getBaseUrl } from './helpers';

test.describe('Ride lifecycle', () => {
  test('create ride, deep link, check-in OnSite, edit title, delete with cleanup', async ({
    page,
    request,
  }) => {
    let rideId = '';
    try {
      await loginAsAlex(page);

      await page.goto('/rides/new');
      await expect(page.locator('h2', { hasText: 'Создание покатушки' })).toBeVisible({
        timeout: 10000,
      });

      const rideTitle = `E2E покатушка ${Date.now()}`;
      await page
        .locator('input[placeholder="Вечерний прохват по грязи..."]')
        .fill(rideTitle);
      await page
        .locator('textarea[placeholder^="Грязь"]')
        .fill('Автоматический E2E-тест: проверка полного жизненного цикла покатушки.');

      const selects = page.locator('select.input-field');
      await expect
        .poll(async () => await selects.nth(0).locator('option').count(), { timeout: 10000 })
        .toBeGreaterThan(1);
      await expect
        .poll(async () => await selects.nth(1).locator('option').count(), { timeout: 10000 })
        .toBeGreaterThan(1);
      await selects.nth(0).selectOption({ index: 1 });
      await selects.nth(1).selectOption({ index: 1 });

      // GPX upload sets start coordinates and track without a Yandex map click.
      const gpx = `<?xml version="1.0" encoding="UTF-8"?>
<gpx version="1.1" creator="PROHVAT E2E" xmlns="http://www.topografix.com/GPX/1/1">
  <trk><name>E2E track</name><trkseg>
    <trkpt lat="55.7558" lon="37.6173"></trkpt>
    <trkpt lat="55.7600" lon="37.6250"></trkpt>
  </trkseg></trk>
</gpx>`;
      await page.locator('#gpx-file').setInputFiles({
        name: 'e2e-track.gpx',
        mimeType: 'application/gpx+xml',
        buffer: Buffer.from(gpx, 'utf-8'),
      });
      await expect(page.locator('.coords')).toContainText('Координаты:', { timeout: 10000 });

      const createResponsePromise = page.waitForResponse(
        (resp) =>
          /\/api\/rides$/.test(new URL(resp.url()).pathname) &&
          resp.request().method() === 'POST'
      );
      await page.getByRole('button', { name: /Опубликовать/ }).click();
      const createResponse = await createResponsePromise;
      expect(createResponse.status(), 'create ride HTTP status').toBe(200);
      const createData = await createResponse.json();
      rideId = createData.id || createData.Id;
      expect(rideId, 'created ride id').toBeTruthy();

      await page.waitForURL((url) => url.pathname === '/', { timeout: 15000 });

      // Open by deep link.
      await page.goto(`/?rideId=${rideId}`);
      const modal = page.locator('.modal-content');
      await expect(modal).toBeVisible({ timeout: 15000 });
      await expect(modal.locator('.modal-header h2')).toHaveText(rideTitle, {
        timeout: 10000,
      });

      // Check-in OnSite.
      const onsiteButton = modal.locator('.checkin-btn', { hasText: 'Я на месте' });
      await expect(onsiteButton).toBeVisible({ timeout: 10000 });
      await onsiteButton.click();
      await expect(modal.locator('.checkin-current')).toContainText('На месте', {
        timeout: 10000,
      });

      // Edit title.
      const updatedTitle = `${rideTitle} (обновлено)`;
      await modal.getByRole('button', { name: /Редактировать/ }).click();
      const editInput = modal.locator('.edit-input');
      await expect(editInput).toBeVisible({ timeout: 5000 });
      await editInput.fill(updatedTitle);
      await modal.getByRole('button', { name: /Сохранить/ }).click();
      await expect(modal.locator('.modal-header h2')).toHaveText(updatedTitle, {
        timeout: 10000,
      });

      // Delete ride and confirm cleanup.
      page.once('dialog', (dialog) => dialog.accept());
      const deleteResponsePromise = page.waitForResponse(
        (resp) =>
          /\/api\/rides\/[^/]+$/.test(new URL(resp.url()).pathname) &&
          resp.request().method() === 'DELETE'
      );
      await modal.getByRole('button', { name: /Удалить/ }).click();
      const deleteResponse = await deleteResponsePromise;
      expect(deleteResponse.status(), 'delete ride HTTP status').toBeLessThan(300);
      await expect(modal).not.toBeVisible({ timeout: 10000 });

      const deletedCheck = await request.get(`${getBaseUrl()}/api/rides/${rideId}`);
      expect(deletedCheck.status(), 'deleted ride should return 404').toBe(404);
      rideId = '';
    } finally {
      await deleteRideBestEffort(rideId, page, request);
    }
  });
});
