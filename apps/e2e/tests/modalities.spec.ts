import { readFileSync } from 'node:fs';
import { expect, test, type Page } from '@playwright/test';

/**
 * MVP 2, M9: the three modalities and the two event types on the public site (DP-30 Hall of Fame per modality,
 * DP-31 Clubs numbers apart and summed on the profile, D16 long and short events).
 */
const fixture = (name: string): unknown =>
  JSON.parse(readFileSync(new URL(`../../../packages/contracts/fixtures/${name}`, import.meta.url), 'utf8'));

const PLAYER = '0193a000-0000-7000-8000-0000000000aa';

async function serve(page: Page, files: Record<string, unknown>, currentSeason: string | null = null) {
  await page.route('**/data/manifest.json*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        schemaVersion: 1,
        generatedAt: '2026-12-03T12:00:00+00:00',
        league: { name: 'Griffy Champions League', tagline: null, logoPath: null, instagram: null },
        currentSeason,
        files: Object.fromEntries(
          Object.keys(files).map((key, i) => [key, { path: `${key}.json`, sha256: String(i).repeat(64) }]),
        ),
      }),
    }),
  );
  for (const [key, body] of Object.entries(files)) {
    await page.route(`**/data/${key}.json*`, (route) =>
      route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
    );
  }
}

test('Hall of Fame shows overall rankings and one tab per modality (DP-30)', async ({ page }) => {
  const hall = structuredClone(fixture('hall-of-fame.example.json')) as {
    rankings: { key: string; entries: { value: number }[] }[];
    byModality?: unknown;
  };
  const clubsOnly = structuredClone(hall.rankings);
  for (const ranking of clubsOnly) for (const entry of ranking.entries) entry.value = 99;
  hall.byModality = [
    { modality: 'RealClubs', rankings: hall.rankings },
    { modality: 'Clubs', rankings: clubsOnly },
  ];
  await serve(page, { hallOfFame: hall, participants: fixture('participants.example.json') });
  await page.goto('/hall-da-fama');
  const tabs = page.getByRole('tablist', { name: 'Modalidade dos rankings' });
  await expect(tabs.getByRole('tab', { name: 'Geral' })).toHaveAttribute('aria-selected', 'true');
  await expect(page.getByTestId('rankings')).not.toContainText('99');
  await tabs.getByRole('tab', { name: 'Clubs (Pro Clubs)' }).click();
  await expect(page.getByTestId('rankings')).toContainText('99');
  await expect(page.getByText('Só esta modalidade.')).toBeVisible();
});

test('a single modality shows no tabs (MVP 1 data)', async ({ page }) => {
  await serve(page, { hallOfFame: fixture('hall-of-fame.example.json') });
  await page.goto('/hall-da-fama');
  await expect(page.getByRole('tablist', { name: 'Modalidade dos rankings' })).toHaveCount(0);
});

test('profile shows 1x1, Clubs and the total apart (DP-31)', async ({ page }) => {
  const stats = structuredClone(fixture('stats.example.json')) as {
    seasons: { players: Record<string, unknown>[] }[];
    career: { players: Record<string, unknown>[]; highlights: unknown };
    clubsPlayerCareer?: unknown;
    combinedCareer?: unknown;
  };
  const oneVsOne = stats.seasons[0]?.players.find((p) => p.participantId === PLAYER);
  if (!oneVsOne) throw new Error('stats fixture changed');
  const clubs = { ...oneVsOne, played: 4, wins: 3 };
  const total = { ...oneVsOne, played: 5, wins: 4 };
  stats.career.players = [oneVsOne];
  stats.clubsPlayerCareer = { players: [clubs], highlights: stats.career.highlights };
  stats.combinedCareer = { players: [total], highlights: stats.career.highlights };
  await serve(page, { stats, participants: fixture('participants.example.json') });
  await page.goto(`/jogadores/${PLAYER}`);
  const split = page.getByRole('heading', { name: '1x1, Clubs e total' }).locator('..');
  await expect(split).toContainText('1x1 (Clubes reais e Ultimate Team)');
  await expect(split).toContainText('Clubs (Pro Clubs)');
  await expect(split).toContainText('Total');
});

test('long event shows its type and tolerance (D16)', async ({ page }) => {
  const seasons = structuredClone(fixture('seasons.example.json')) as { seasons: Record<string, unknown>[] };
  const season = seasons.seasons[0];
  if (!season) throw new Error('seasons fixture changed');
  season.schedule = {
    eventType: 'MultiDay',
    toleranceMinutes: 15,
    maxIntervalMinutes: 10,
    matchMinutes: 20,
    rosterDeadlineHours: 2,
    checkInMinutes: 60,
    competitorResults: true,
  };
  await serve(page, { seasons }, season.id as string);
  await page.goto('/campeonato');
  await expect(page.getByTestId('event-type')).toContainText('Evento longo');
  await expect(page.getByText('15 min')).toBeVisible();
});
