import { expect, test } from '@playwright/test';

/** E8 (LGPD): privacy policy with the public contact for data requests. */

test('privacy page shows what is public, the retention and how to ask for data', async ({
  page,
  isMobile,
}) => {
  await page.route('**/data/manifest.json*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        schemaVersion: 1,
        generatedAt: '2026-12-03T12:00:00+00:00',
        league: {
          name: 'Griffy Champions League',
          tagline: null,
          logoPath: null,
          instagram: 'griffy.fc',
          contactEmail: 'contato@griffy.test',
        },
        currentSeason: null,
        files: {},
      }),
    }),
  );
  await page.goto('/');
  if (isMobile) await page.getByRole('button', { name: 'Abrir menu' }).click();
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Privacidade' })
    .filter({ visible: true })
    .click();
  await expect(page.getByRole('heading', { level: 1, name: 'Privacidade' })).toBeVisible();
  await expect(page.getByTestId('privacy-policy')).toContainText('180 dias');
  const contact = page.getByTestId('privacy-contact');
  await expect(contact.getByRole('link', { name: 'Instagram @griffy.fc' })).toHaveAttribute(
    'href',
    'https://instagram.com/griffy.fc',
  );
  await expect(contact.getByRole('link', { name: 'contato@griffy.test' })).toHaveAttribute(
    'href',
    'mailto:contato@griffy.test',
  );
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow).toBeLessThanOrEqual(1);
});
