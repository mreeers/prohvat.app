import { test, expect } from '@playwright/test';

test.describe('PWA & offline', () => {
  test('manifest.webmanifest and service worker are available with required fields', async ({ request }) => {
    const manifestRes = await request.get('/manifest.webmanifest');
    expect(manifestRes.status(), 'manifest HTTP status').toBe(200);

    const manifest = await manifestRes.json();
    expect(manifest.name).toContain('PROHVAT.APP');
    expect(manifest.short_name).toBe('PROHVAT');
    expect(manifest.start_url).toBe('/');
    expect(manifest.display).toBe('standalone');
    expect(manifest.background_color).toBe('#0b0e13');
    expect(manifest.theme_color).toBe('#0b0e13');
    expect(manifest.lang).toBe('ru');
    expect(Array.isArray(manifest.icons)).toBeTruthy();

    const iconSources = manifest.icons.map((icon: any) => icon.src);
    expect(iconSources).toEqual(expect.arrayContaining([
      '/icon-192.png',
      '/icon-512.png',
      '/favicon.svg',
    ]));

    for (const iconPath of ['/icon-192.png', '/icon-512.png']) {
      const iconRes = await request.get(iconPath);
      expect(iconRes.status(), `HTTP status for ${iconPath}`).toBe(200);
    }

    const swRes = await request.get('/sw.js');
    expect(swRes.status(), 'service worker HTTP status').toBe(200);
  });

  test('offline banner appears at 390x844 and SOS button opens SosModal', async ({ page, context }) => {
    const pageErrors: string[] = [];
    page.on('pageerror', (error) => pageErrors.push(error.message));

    await page.setViewportSize({ width: 390, height: 844 });
    const response = await page.goto('/', { waitUntil: 'domcontentloaded' });
    expect(response, 'main page navigation response').not.toBeNull();
    expect(response!.status(), 'main page HTTP status').toBe(200);
    await page.waitForTimeout(600);

    await context.setOffline(true);

    const banner = page.getByTestId('offline-banner');
    await expect(banner).toBeVisible({ timeout: 5000 });
    await expect(banner).toContainText('Нет сети — доступен офлайн-SMS SOS');

    const scrollWidth = await page.evaluate(() => document.documentElement.scrollWidth);
    expect(scrollWidth, 'documentElement.scrollWidth at 390x844').toBeLessThanOrEqual(390);

    await banner.getByRole('button', { name: 'SOS' }).click();
    await expect(page.locator('.sos-modal')).toBeVisible({ timeout: 5000 });
    await expect(page.locator('.sos-modal h2')).toContainText('ЭКСТРЕННЫЙ SOS');

    expect(pageErrors, 'uncaught page errors').toEqual([]);
    await context.setOffline(false);
  });
});
