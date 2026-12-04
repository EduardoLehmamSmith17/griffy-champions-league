import { readFileSync } from 'node:fs';
import { expect, test, type Page } from '@playwright/test';

/** MVP 3 E6 (D26): consolidated rankings, Griffy Rating with its public formula and the matches behind each number. */

const fixture = (name: string) =>
  JSON.parse(
    readFileSync(new URL(`../../../packages/contracts/fixtures/${name}`, import.meta.url), 'utf8'),
  ) as Record<string, unknown>;

const seasonId = '0193a000-0000-7000-8000-0000000000c1';

async function serve(page: Page, minimum = 1) {
  const data: Record<string, unknown> = {
    seasons: fixture('seasons.example.json'),
    matches: fixture('matches.example.json'),
    participants: fixture('participants.example.json'),
    events: fixture('events.example.json'),
    stats: fixture('stats.example.json'),
    hallOfFame: { ...fixture('hall-of-fame.example.json'), rankingMinimumMatches: minimum },
  };
  await page.route('**/data/manifest.json*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        schemaVersion: 1,
        generatedAt: '2026-12-03T12:00:00+00:00',
        league: { name: 'Griffy Champions League', tagline: null, logoPath: null, instagram: null },
        currentSeason: seasonId,
        features: { events: true },
        files: Object.fromEntries(
          Object.keys(data).map((key, i) => [key, { path: `${key}.json`, sha256: String(i).repeat(64) }]),
        ),
      }),
    }),
  );
  for (const [key, body] of Object.entries(data)) {
    await page.route(`**/data/${key}.json*`, (route) =>
      route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
    );
  }
}

async function checkPage(page: Page) {
  await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1);
  const unnamed = await page.evaluate(() =>
    [...document.querySelectorAll('main a, main button, main select, main input')]
      .filter((el) => {
        const label =
          el.getAttribute('aria-label') ??
          (el.id ? document.querySelector(`label[for="${el.id}"]`)?.textContent : null) ??
          el.textContent;
        return !label || label.trim() === '';
      })
      .map((el) => el.outerHTML.slice(0, 80)),
  );
  expect(unnamed).toEqual([]);
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow).toBeLessThanOrEqual(1);
}

test('Griffy Rating ranking explains the formula and leads to the matches behind it', async ({
  page,
  isMobile,
}) => {
  await serve(page);
  await page.goto('/');
  if (isMobile) await page.getByRole('button', { name: 'Abrir menu' }).click();
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name: 'Rankings' })
    .filter({ visible: true })
    .click();
  await expect(page.getByRole('heading', { level: 1, name: 'Rankings' })).toBeVisible();
  await expect(page.getByTestId('ranking-row')).toHaveCount(2);
  await expect(page.getByTestId('ranking-value').first()).toHaveText('1516');
  await expect(page.getByTestId('rating-formula')).toContainText('1500');
  await checkPage(page);

  await page.getByRole('button', { name: 'Ver as partidas de Jogador Exemplo' }).click();
  await page.getByRole('link', { name: /1500 → 1516 \(\+16\)/ }).click();
  await expect(page.getByTestId('match-score')).toHaveText('2 x 1');
});

test('normalized metric per competition lists the official matches', async ({ page }) => {
  await serve(page);
  await page.goto('/rankings');
  await page.getByLabel('Métrica').selectOption('pointsPercentage');
  await page.getByLabel('Nível').selectOption('competition');
  await expect(page.getByTestId('ranking-rules')).toContainText('pelo menos 1 partidas');
  await expect(page.getByTestId('ranking-value').first()).toHaveText('100%');
  await page.getByRole('button', { name: 'Ver as partidas de Jogador Exemplo' }).click();
  await expect(page.getByRole('link', { name: /2 x 1/ })).toBeVisible();
  await checkPage(page);
});

test('the minimum of matches keeps small samples out', async ({ page }) => {
  await serve(page, 10);
  await page.goto('/rankings');
  await expect(page.getByText('Ninguém neste ranking ainda')).toBeVisible();
  await page.getByLabel('Métrica').selectOption('wins');
  await expect(page.getByTestId('ranking-row')).toHaveCount(1);
});
