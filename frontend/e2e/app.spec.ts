import { expect, test } from '@playwright/test';

const mockConfig = {
  databases: [
    { key: 'object-relational', label: 'Relacyjno-obiektowa', mode: 'mock' },
    { key: 'relational', label: 'Relacyjna', mode: 'mock' },
    { key: 'mongodb', label: 'MongoDB', mode: 'mock' },
  ],
  defaultDatabase: 'relational',
};

test.beforeEach(async ({ page }) => {
  await page.route('**/config.json', (route) => route.fulfill({ json: mockConfig }));
});

test('przełącza bazy i pokazuje dane wybranej bazy', async ({ page }) => {
  await page.goto('/relational/teams');
  await expect(page.getByText('Legia Warszawa')).toBeVisible();

  await page.getByText('MongoDB', { exact: true }).click();

  await expect(page).toHaveURL(/\/mongodb\/teams$/);
  await expect(page.getByText('Lech Poznań')).toBeVisible();
  await expect(page.getByText('Legia Warszawa')).toHaveCount(0);
});

test('dodaje kraj i wyświetla jego szczegóły', async ({ page }) => {
  await page.goto('/relational/countries/new');
  await page.getByLabel(/Nazwa/).fill('Niemcy');
  await page.getByLabel(/Kod ISO/).fill('de');
  await page.getByRole('button', { name: 'Dodaj' }).click();

  await expect(page).toHaveURL(/\/relational\/countries\/\d+$/);
  await expect(page.getByRole('heading', { name: 'Niemcy (DE)' })).toBeVisible();
});

test('nie wysyła formularza z pustymi polami wymaganymi', async ({ page }) => {
  await page.goto('/relational/countries/new');
  await page.getByRole('button', { name: 'Dodaj' }).click();
  await expect(page.getByText('Pole jest wymagane.')).toHaveCount(2);
});
