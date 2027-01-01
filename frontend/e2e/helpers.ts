import { expect, Page, APIRequestContext } from '@playwright/test';

export const E2E_EMAIL = 'alex@prohvat.app';
export const E2E_PASSWORD = '0102';

export function getBaseUrl(): string {
  return process.env.PLAYWRIGHT_BASE_URL || 'https://prohvat.app';
}

export async function loginAsAlex(page: Page): Promise<string> {
  await page.goto('/auth/login');
  await page.locator('input[type="email"]').fill(E2E_EMAIL);
  await page.locator('input[type="password"]').fill(E2E_PASSWORD);

  const loginResponsePromise = page.waitForResponse(
    (resp) => resp.url().includes('/api/auth/login') && resp.request().method() === 'POST'
  );
  await page.locator('button[type="submit"]').click();
  const response = await loginResponsePromise;
  expect(response.status(), 'login API should return 200').toBe(200);

  await page.waitForFunction(() => !!localStorage.getItem('jwt_token'), null, { timeout: 15000 });
  const token = await page.evaluate(() => localStorage.getItem('jwt_token') || '');
  expect(token.length).toBeGreaterThan(20);
  return token;
}

export async function getTokenFromBrowserOrApi(page: Page, request: APIRequestContext): Promise<string> {
  let token = '';
  try {
    token = await page.evaluate(() => localStorage.getItem('jwt_token') || '');
  } catch {
    token = '';
  }
  if (token && token.length > 20) return token;

  const res = await request.post(`${getBaseUrl()}/api/auth/login`, {
    data: { email: E2E_EMAIL, password: E2E_PASSWORD },
  });
  if (res.ok()) {
    const data = await res.json();
    token = data.token || data.Token || '';
  }
  return token;
}

export async function cleanupLookingForCompany(
  page: Page,
  request: APIRequestContext
): Promise<void> {
  try {
    const token = await getTokenFromBrowserOrApi(page, request);
    if (!token) return;
    await request.put(`${getBaseUrl()}/api/profile/looking-for-company`, {
      headers: { Authorization: `Bearer ${token}` },
      data: {
        isLookingForCompany: false,
        note: null,
      },
    });
  } catch {
    // best-effort cleanup
  }
}

export async function deleteRideBestEffort(
  rideId: string,
  page: Page,
  request: APIRequestContext
): Promise<void> {
  if (!rideId) return;
  try {
    const token = await getTokenFromBrowserOrApi(page, request);
    if (!token) return;
    await request.delete(`${getBaseUrl()}/api/rides/${rideId}`, {
      headers: { Authorization: `Bearer ${token}` },
    });
  } catch {
    // best-effort cleanup
  }
}
