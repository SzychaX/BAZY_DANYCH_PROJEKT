import { readFileSync } from 'node:fs';
import { expect, test } from '@playwright/test';

// Run only with an isolated MongoDB database and BACKEND_MONGODB_URL pointing to its API.
test.skip(process.env.MONGODB_E2E !== '1', 'Wymaga osobnej bazy testowej MongoDB.');

test('zapisuje kraj w MongoDB i zachowuje go po przełączeniu baz', async ({ page, request }) => {
  const config = JSON.parse(readFileSync('public/config.json', 'utf8')) as {
    databases: { key: string; mode: string }[];
    defaultDatabase: string;
  };
  expect(config.databases.find((db) => db.key === 'mongodb')?.mode).toBe('gateway');
  // Only MongoDB uses the real test service. The other sources stay isolated in mocks.
  for (const db of config.databases) if (db.key !== 'mongodb') db.mode = 'mock';
  await page.route('**/config.json', (route) => route.fulfill({ json: config }));

  let createdId: string | undefined;
  try {
    await page.goto('/mongodb/countries/new');
    await expect(page.getByRole('button', { name: 'Dodaj' })).toBeEnabled();
    await page.getByLabel(/Nazwa/).fill('Kraj testowy Mongo');
    await page.getByLabel(/Kod ISO/).fill('XZ');
    const saved = page.waitForResponse(
      (response) => response.url().includes('/db/mongodb/api/v1/countries') && response.request().method() === 'POST',
    );
    await page.getByRole('button', { name: 'Dodaj' }).click();
    const response = await saved;
    expect(response.status()).toBe(201);
    const country = (await response.json()) as { id: string; name: string };
    createdId = country.id;
    await expect(page.getByRole('heading', { name: 'Kraj testowy Mongo (XZ)' })).toBeVisible();

    const stored = await request.get(`/db/mongodb/api/v1/countries/${createdId}`);
    expect(stored.ok()).toBeTruthy();
    expect((await stored.json()).name).toBe('Kraj testowy Mongo');

    await page.getByText('Relacyjna', { exact: true }).click();
    await expect(page).toHaveURL(/\/relational\//);
    await expect(page.getByText('Kraj testowy Mongo')).toHaveCount(0);
    await page.goto(`/mongodb/countries/${createdId}`);
    await expect(page.getByRole('heading', { name: 'Kraj testowy Mongo (XZ)' })).toBeVisible();
  } finally {
    if (createdId) {
      const deleted = await request.delete(`/db/mongodb/api/v1/countries/${createdId}`);
      expect(deleted.status()).toBe(204);
    }
  }
});
