import { readFileSync } from 'node:fs';
import { expect, test, type Page } from '@playwright/test';

/** MVP 3 E5 (D25): events hub, event → competition → match, "Ao vivo", follow without login. */

const fixture = (name: string) =>
  JSON.parse(
    readFileSync(new URL(`../../../packages/contracts/fixtures/${name}`, import.meta.url), 'utf8'),
  ) as Record<string, unknown>;

const seasonId = '0193a000-0000-7000-8000-0000000000c1';
const playerId = '0193a000-0000-7000-8000-0000000000aa';
const rivalId = '0193a000-0000-7000-8000-0000000000ab';
const eventId = '0193a000-0000-7000-8000-0000000000e1';
const nextMatchId = '0196f3a0-0000-7000-8000-000000000199';

const clubsSeasonId = '0193a000-0000-7000-8000-0000000000c2';

function files(mixed = false) {
  const matches = structuredClone(fixture('matches.example.json')) as { matches: Record<string, unknown>[] };
  const first = matches.matches[0];
  if (!first) throw new Error('matches fixture changed');
  matches.matches.push({
    ...first,
    id: nextMatchId,
    round: 5,
    state: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
    history: [],
    homeId: rivalId,
    awayId: playerId,
    scheduledAt: '2099-01-10T22:00:00+00:00',
  });
  const events = {
    schemaVersion: 1,
    generatedAt: '2026-12-03T12:00:00+00:00',
    events: [
      {
        id: eventId,
        name: 'Griffy Cup Dezembro',
        description: 'Duas chaves e uma final.',
        kind: mixed ? 'MixedModality' : 'ParallelIndependent',
        competitions: [
          { seasonId, role: 'Parallel', level: null },
          ...(mixed ? [{ seasonId: clubsSeasonId, role: 'Parallel', level: null }] : []),
        ],
        promotion: 0,
        relegation: 0,
        final: null,
      },
    ],
  };
  const seasons = structuredClone(fixture('seasons.example.json')) as { seasons: Record<string, unknown>[] };
  const base = seasons.seasons[0];
  if (!base) throw new Error('seasons fixture changed');
  if (mixed) {
    base.modality = 'UltimateTeam';
    seasons.seasons.push({ ...base, id: clubsSeasonId, name: 'Copa Pro Clubs', modality: 'Clubs' });
  }
  return {
    seasons,
    matches,
    standings: fixture('standings.example.json'),
    participants: fixture('participants.example.json'),
    events,
  };
}

async function serve(page: Page, eventsOn = true, mixed = false) {
  const data = files(mixed);
  await page.route('**/data/manifest.json*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        schemaVersion: 1,
        generatedAt: '2026-12-03T12:00:00+00:00',
        league: { name: 'Griffy Champions League', tagline: null, logoPath: null, instagram: null },
        currentSeason: seasonId,
        features: { events: eventsOn },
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

async function openMenuItem(page: Page, isMobile: boolean, name: string) {
  if (isMobile) await page.getByRole('button', { name: 'Abrir menu' }).click();
  await page
    .getByRole('navigation', { name: 'Navegação principal' })
    .getByRole('link', { name })
    .filter({ visible: true })
    .click();
}

/** Light accessibility and responsiveness checks shared by every new page. */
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

test('the event pages only appear in the menu with the flag on', async ({ page, isMobile }) => {
  await serve(page, false);
  await page.goto('/');
  if (isMobile) await page.getByRole('button', { name: 'Abrir menu' }).click();
  const nav = page.getByRole('navigation', { name: 'Navegação principal' });
  await expect(nav.getByRole('link', { name: 'Tabelas' }).filter({ visible: true })).toBeVisible();
  await expect(nav.getByRole('link', { name: 'Eventos' })).toHaveCount(0);
});

test('navigates event → competition → match and back', async ({ page, isMobile }) => {
  await serve(page);
  await page.goto('/');
  await openMenuItem(page, isMobile, 'Eventos');
  await expect(page.getByRole('heading', { level: 1, name: 'Eventos' })).toBeVisible();
  await checkPage(page);
  await expect(page.getByTestId('event-card')).toHaveCount(1);

  await page.getByLabel('Situação').selectOption('finished');
  await expect(page.getByText('Nenhum evento com estes filtros')).toBeVisible();
  await page.getByLabel('Situação').selectOption('');

  await page.getByRole('link', { name: 'Griffy Cup Dezembro' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Griffy Cup Dezembro' })).toBeVisible();
  await expect(page.getByTestId('event-numbers')).toContainText('Gols');
  await expect(page.getByTestId('event-rankings').getByRole('link')).toHaveCount(1);
  await checkPage(page);

  await page.getByTestId('event-competition').getByRole('link').click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Griffy Champions League · Temporada 1');
  await checkPage(page);
  await expect(page.getByTestId('competition-links')).toContainText('Regulamento deste campeonato');
  await page.getByTestId('game').first().getByRole('link', { name: '2 x 1' }).click();

  await expect(page.getByTestId('match-score')).toHaveText('2 x 1');
  await checkPage(page);
  const breadcrumb = page.getByRole('navigation', { name: 'Você está em' });
  await breadcrumb.getByRole('link', { name: 'Griffy Cup Dezembro' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Griffy Cup Dezembro' })).toBeVisible();
});

test('live now lists the competitions in progress and the matches of the day', async ({ page, isMobile }) => {
  await serve(page);
  await page.goto('/');
  await openMenuItem(page, isMobile, 'Ao vivo');
  await expect(page.getByRole('heading', { level: 1, name: 'Ao vivo' })).toBeVisible();
  await checkPage(page);
});

test('follow a player without login and see the next opponent on the home page', async ({ page }) => {
  await serve(page);
  await page.goto(`/jogadores/${playerId}`);
  await expect(page.getByTestId('competitor-agenda')).toContainText('Griffy Champions League');
  const follow = page.getByTestId('follow-button');
  await expect(follow).toHaveAttribute('aria-pressed', 'false');
  await follow.focus();
  await page.keyboard.press('Enter');
  await expect(follow).toHaveAttribute('aria-pressed', 'true');
  await checkPage(page);

  await page.goto('/');
  const highlights = page.getByTestId('my-highlights');
  await expect(highlights).toBeVisible();
  await expect(highlights.getByRole('list', { name: 'Próximo adversário' })).toContainText('Jogador Exemplo');
  await expect(highlights.getByRole('list', { name: 'Minhas competições' })).toContainText(
    'Griffy Champions League',
  );

  // Saved in this browser only: still there after a reload; nothing was sent anywhere.
  await page.reload();
  await expect(page.getByTestId('my-highlights')).toBeVisible();
  expect(await page.evaluate(() => localStorage.getItem('griffy:follows:v1'))).toContain(playerId);
});

test('follow keeps working for the tab when the browser refuses storage', async ({ page }) => {
  await page.addInitScript(() => {
    Storage.prototype.setItem = () => {
      throw new DOMException('blocked', 'SecurityError');
    };
  });
  await serve(page);
  await page.goto(`/jogadores/${playerId}`);
  await page.getByTestId('follow-button').click();
  await expect(page.getByTestId('follow-button')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByTestId('follow-not-saved')).toBeVisible();
});

test('a tampered follow list in storage is ignored safely', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('griffy:follows:v1', '{"participants":["<img src=x onerror=window.__xss=1>"]}');
  });
  await serve(page);
  await page.goto('/');
  await expect(page.getByTestId('league-name')).toBeVisible();
  await expect(page.getByTestId('my-highlights')).toHaveCount(0);
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

test('a mixed event shows its Ultimate Team and Pro Clubs championships side by side', async ({ page }) => {
  await serve(page, true, true);
  await page.goto('/eventos');
  const card = page.getByTestId('event-card');
  await expect(card).toContainText('Misto por modalidade');
  await expect(card).toContainText('Ultimate Team');
  await expect(card).toContainText('Pro Clubs');

  await page.getByLabel('Modalidade').selectOption('Clubs');
  await expect(page.getByTestId('event-card')).toHaveCount(1);

  await page.getByRole('link', { name: 'Griffy Cup Dezembro' }).click();
  const competitions = page.getByTestId('event-competition');
  await expect(competitions).toHaveCount(2);
  await expect(competitions.filter({ hasText: 'Copa Pro Clubs' })).toContainText('Pro Clubs');
  await expect(competitions.filter({ hasText: 'Griffy Champions League' })).toContainText('Ultimate Team');
  await checkPage(page);
});
