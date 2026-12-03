import { readFileSync } from 'node:fs';
import { expect, test, type Page } from '@playwright/test';

/** CSP exactly as shipped in the build's _headers file (vite preview does not apply _headers). */
function builtCsp(): string {
  const headers = readFileSync(new URL('../../public/dist/_headers', import.meta.url), 'utf8');
  const line = headers.split('\n').find((l) => l.trim().startsWith('Content-Security-Policy:'));
  if (!line) throw new Error('Content-Security-Policy missing from dist/_headers');
  return (line.split('Content-Security-Policy:')[1] ?? '').trim();
}

const manifest = (leagueName: string) => ({
  schemaVersion: 1,
  generatedAt: '2026-11-28T12:00:00.1234567+00:00',
  league: { name: leagueName, tagline: null, logoPath: null, instagram: null },
  currentSeason: null,
  files: {},
});

async function serveManifest(page: Page, body: unknown | null) {
  await page.route('**/data/manifest.json*', (route) =>
    body === null
      ? route.fulfill({ status: 404, body: '' })
      : route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
  );
}

async function applyProductionCsp(page: Page) {
  const csp = builtCsp();
  await page.route(
    (url) => !url.pathname.startsWith('/data/'),
    async (route) => {
      const response = await route.fetch();
      await route.fulfill({ response, headers: { ...response.headers(), 'content-security-policy': csp } });
    },
  );
}

test('shows an empty state when nothing has been published', async ({ page }) => {
  await serveManifest(page, null);
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Nenhum dado publicado ainda' })).toBeVisible();
  // Regression: data pages used to stay on "Carregando…" forever before the first publication.
  for (const path of ['/jogos', '/tabelas', '/jogadores']) {
    await page.goto(path);
    await expect(page.getByRole('status').filter({ hasText: 'Carregando' })).toHaveCount(0);
  }
});

test('renders the published manifest', async ({ page }) => {
  await serveManifest(page, manifest('Griffy Champions League'));
  await page.goto('/');
  await expect(page.getByTestId('league-name')).toHaveText('Griffy Champions League');
  await expect(page.getByText('Nenhum campeonato em andamento.')).toBeVisible();
});

test('renders an XSS payload from published data as plain text (D10)', async ({ page }) => {
  const payload = '<img src=x onerror="window.__xss=1"><b>x</b>';
  await serveManifest(page, manifest(payload));
  await page.goto('/');
  await expect(page.getByTestId('league-name')).toHaveText(payload);
  await expect(page.getByTestId('league-name').locator('img, b')).toHaveCount(0);
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

test('rejects published data that breaks the contract', async ({ page }) => {
  await serveManifest(page, { ...manifest('Griffy'), adminNotes: 'privado' });
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Não foi possível carregar os dados' })).toBeVisible();
});

test('works under the production CSP without violations', async ({ page }) => {
  const violations: string[] = [];
  page.on('console', (message) => {
    if (message.type() === 'error' && /content security policy/i.test(message.text()))
      violations.push(message.text());
  });
  await applyProductionCsp(page);
  await serveManifest(page, manifest('Griffy Champions League'));
  await page.goto('/');
  await expect(page.getByTestId('league-name')).toBeVisible();
  expect(violations).toEqual([]);
});

test('every public section is reachable from the navigation', async ({ page, isMobile }) => {
  await serveManifest(page, null);
  await page.goto('/');
  const sections = [
    'Campeonato atual',
    'Tabelas',
    'Jogos',
    'Jogadores',
    'Rivalidades',
    'Hall da Fama',
    'Regulamento',
    'Transparência',
  ];
  for (const section of sections) {
    if (isMobile) await page.getByRole('button', { name: 'Abrir menu' }).click();
    await page
      .getByRole('navigation', { name: 'Navegação principal' })
      .getByRole('link', { name: section })
      .filter({ visible: true })
      .click();
    await expect(page.getByRole('heading', { level: 1, name: section })).toBeVisible();
  }
});

const participantsFile = (participants: unknown[]) => ({
  schemaVersion: 1,
  generatedAt: '2026-11-28T12:00:00+00:00',
  participants,
});

const player = (displayName: string, extra: Record<string, unknown> = {}) => ({
  id: '0193a000-0000-7000-8000-0000000000aa',
  displayName,
  photoPath: null,
  platforms: [{ code: 'PS5', name: 'PlayStation 5' }],
  identities: [{ kind: 'Psn', value: 'psn-publica' }],
  club: null,
  archived: false,
  ...extra,
});

async function servePlayers(page: Page, participants: unknown[]) {
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    files: { participants: { path: 'participants.json', sha256: 'a'.repeat(64) } },
  });
  await page.route('**/data/participants.json*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(participantsFile(participants)),
    }),
  );
}

test('players page lists published profiles with consented identities', async ({ page }) => {
  await servePlayers(page, [player('Craque')]);
  await page.goto('/jogadores');
  await expect(page.getByTestId('player-name')).toHaveText('Craque');
  await expect(page.getByText('PlayStation 5')).toBeVisible();
  await expect(page.getByText('psn-publica')).toBeVisible();
});

test('players page refuses a file that carries private fields', async ({ page }) => {
  await servePlayers(page, [player('Craque', { fullName: 'Nome Secreto' })]);
  await page.goto('/jogadores');
  await expect(page.getByRole('heading', { name: 'Não foi possível carregar os jogadores' })).toBeVisible();
  await expect(page.getByText('Nome Secreto')).toHaveCount(0);
});

test('player names with XSS payloads are rendered as text (D10)', async ({ page }) => {
  const payload = '<img src=x onerror="window.__xss=1">';
  await servePlayers(page, [player(payload)]);
  await page.goto('/jogadores');
  await expect(page.getByTestId('player-name')).toHaveText(payload);
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

const seasonsFixture = JSON.parse(
  readFileSync(new URL('../../../packages/contracts/fixtures/seasons.example.json', import.meta.url), 'utf8'),
) as {
  seasons: ({ id: string; divisions: { platformMerges: { publicReason: string }[] }[] } & Record<
    string,
    unknown
  >)[];
};

async function serveSeason(page: Page, publicReason: string, extra: Record<string, unknown> = {}) {
  const data = structuredClone(seasonsFixture);
  const season = data.seasons[0];
  const merge = season?.divisions[0]?.platformMerges[0];
  if (!season || !merge) throw new Error('seasons fixture changed');
  merge.publicReason = publicReason;
  Object.assign(season, extra);
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    currentSeason: season.id,
    files: { seasons: { path: 'seasons.json', sha256: 'b'.repeat(64) } },
  });
  await page.route('**/data/seasons.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(data) }),
  );
}

test('current season shows frozen rules, platform exception and entrants', async ({ page }) => {
  await serveSeason(page, 'Só um jogador de PC inscrito nesta edição.');
  await page.goto('/campeonato');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Griffy Champions League · Temporada 1');
  await expect(page.getByText('Só um jogador de PC inscrito nesta edição.')).toBeVisible();
  await expect(page.getByTestId('rules-hash')).toHaveText('9f86d081884c7d65');
  await expect(page.getByTestId('entrant-name')).toContainText('Jogador Exemplo');
  await expect(page.getByText('Confronto direto')).toBeVisible();
});

test('ultimate team season shows the modality and the squad rules (D12, D13)', async ({ page }) => {
  await serveSeason(page, 'Motivo qualquer de teste.', {
    modality: 'UltimateTeam',
    squadRules: {
      maxSquadOverall: 85,
      maxPlayersAboveOverall: null,
      aboveOverall: null,
      rarity: null,
      league: null,
      nationality: null,
      freeText: null,
    },
  });
  await page.goto('/campeonato');
  await expect(page.getByText(/Ultimate Team/).first()).toBeVisible();
  await expect(page.getByTestId('squad-rules')).toContainText('Overall máximo do elenco: 85.');
});

test('player profile shows the ultimate team per game version', async ({ page }) => {
  await servePlayers(page, [
    player('Craque', {
      ultimateTeams: [{ gameVersion: 'EA SPORTS FC 27', name: 'Craque FC', crestPath: null }],
    }),
  ]);
  await page.goto('/jogadores');
  await page.getByTestId('player-name').click();
  await expect(page.getByTestId('ultimate-teams')).toContainText('Craque FC');
});

test('home shows the current season by name', async ({ page }) => {
  await serveSeason(page, 'Motivo qualquer de teste.');
  await page.goto('/');
  await expect(page.getByTestId('current-season')).toHaveText('Griffy Champions League · Temporada 1');
});

test('public reasons with XSS payloads are rendered as text (D10)', async ({ page }) => {
  const payload = '<img src=x onerror="window.__xss=1">';
  await serveSeason(page, payload);
  await page.goto('/campeonato');
  await expect(page.getByText(payload, { exact: false })).toBeVisible();
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

interface TransparencyFixture {
  draws: { status: string; result: { groups: { participantIds: string[] }[] } | null }[];
}

const transparencyFixture = JSON.parse(
  readFileSync(
    new URL('../../../packages/contracts/fixtures/transparency.example.json', import.meta.url),
    'utf8',
  ),
) as TransparencyFixture;

async function serveTransparency(page: Page, data: TransparencyFixture) {
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    files: { transparency: { path: 'transparency.json', sha256: 'c'.repeat(64) } },
  });
  await page.route('**/data/transparency.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(data) }),
  );
}

test('transparency verifies a genuine draw in the browser', async ({ page }) => {
  await serveTransparency(page, transparencyFixture);
  await page.goto('/transparencia');
  await expect(page.getByTestId('draw-card')).toHaveCount(2);
  await expect(page.getByText('Queda de energia durante a transmissão do sorteio.')).toBeVisible();
  await page.getByRole('button', { name: 'Verificar no meu navegador' }).click();
  const checks = page.getByTestId('verification');
  await expect(checks.getByText('confere', { exact: true })).toHaveCount(3);
});

test('transparency flags a tampered result', async ({ page }) => {
  const tampered = structuredClone(transparencyFixture);
  const groups = tampered.draws.find((d) => d.status === 'Confirmed')?.result?.groups;
  const [a, b] = [groups?.[0]?.participantIds, groups?.[1]?.participantIds];
  if (!a || !b) throw new Error('fixture needs two groups');
  [a[0], b[0]] = [b[0] as string, a[0] as string];
  await serveTransparency(page, tampered);
  await page.goto('/transparencia');
  await page.getByRole('button', { name: 'Verificar no meu navegador' }).click();
  await expect(page.getByTestId('verification').getByText('não confere', { exact: true })).toHaveCount(1);
});

const fixture = (name: string) =>
  JSON.parse(
    readFileSync(new URL(`../../../packages/contracts/fixtures/${name}`, import.meta.url), 'utf8'),
  ) as Record<string, unknown>;

/** Season + matches + standings from the shared contract fixtures (same files the C# tests use). */
async function serveResults(page: Page, publicReason?: string) {
  const matches = structuredClone(fixture('matches.example.json')) as {
    matches: { history: { publicReason: string | null }[] }[];
  };
  const corrected = matches.matches[0]?.history[1];
  if (publicReason && corrected) corrected.publicReason = publicReason;
  const files = {
    seasons: seasonsFixture,
    matches,
    standings: fixture('standings.example.json'),
  };
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    currentSeason: seasonsFixture.seasons[0]?.id ?? null,
    files: Object.fromEntries(
      Object.keys(files).map((key, i) => [key, { path: `${key}.json`, sha256: String(i).repeat(64) }]),
    ),
  });
  for (const [key, body] of Object.entries(files)) {
    await page.route(`**/data/${key}.json*`, (route) =>
      route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
    );
  }
}

test('games page shows official results and the public correction reason', async ({ page }) => {
  await serveResults(page);
  await page.goto('/jogos');
  await expect(page.getByTestId('game')).toHaveCount(2);
  await expect(page.getByTestId('game').first()).toContainText('Jogador Exemplo');
  await expect(page.getByTestId('game').first()).toContainText('2 x 1');
  await page.getByText('Histórico público (1)').click();
  await expect(page.getByText('Placar lançado errado; corrigido pela foto do jogo.')).toBeVisible();
});

test('tables page shows the derived standings', async ({ page }) => {
  await serveResults(page);
  await page.goto('/tabelas');
  await expect(page.getByTestId('standing-row')).toHaveCount(2);
  await expect(page.getByTestId('standing-row').first()).toContainText('Jogador Exemplo');
});

test('transparency lists corrections and renders XSS reasons as text (D10)', async ({ page }) => {
  const payload = '<img src=x onerror="window.__xss=1">';
  await serveResults(page, payload);
  await page.route('**/data/transparency.json*', (route) => route.fulfill({ status: 404, body: '' }));
  await page.goto('/transparencia');
  await expect(page.getByTestId('correction')).toContainText(payload);
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

const participantsFixture = fixture('participants.example.json') as {
  participants: { id: string; displayName: string }[];
};

/** Home and profile data from the shared fixtures (dashboard, stats, matches, participants, seasons). */
async function serveStats(page: Page, announcementTitle = 'Rodada 2 liberada') {
  const dashboard = structuredClone(fixture('dashboard.example.json')) as {
    announcements: { title: string }[];
  };
  const notice = dashboard.announcements[0];
  if (notice) notice.title = announcementTitle;
  const files = {
    seasons: seasonsFixture,
    matches: fixture('matches.example.json'),
    stats: fixture('stats.example.json'),
    dashboard,
    participants: participantsFixture,
  };
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    currentSeason: seasonsFixture.seasons[0]?.id ?? null,
    files: Object.fromEntries(
      Object.keys(files).map((key, i) => [key, { path: `${key}.json`, sha256: String(i).repeat(64) }]),
    ),
  });
  for (const [key, body] of Object.entries(files)) {
    await page.route(`**/data/${key}.json*`, (route) =>
      route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
    );
  }
}

test('home shows the season summary, highlights, games and notices', async ({ page }) => {
  await serveStats(page);
  await page.goto('/');
  await expect(page.getByTestId('announcement')).toContainText('Rodada 2 liberada');
  await expect(page.getByTestId('stat-tile').first()).toHaveText('2');
  await expect(page.getByTestId('highlight-topScorer')).toContainText('2 gols');
  await expect(page.getByTestId('home-game')).toHaveCount(2);
});

test('notices with XSS payloads are rendered as text (D10)', async ({ page }) => {
  const payload = '<img src=x onerror="window.__xss=1">';
  await serveStats(page, payload);
  await page.goto('/');
  await expect(page.getByTestId('announcement')).toContainText(payload);
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

test('player profile shows season and career numbers', async ({ page }) => {
  await serveStats(page);
  const player = participantsFixture.participants[0];
  if (!player) throw new Error('participants fixture changed');
  await page.goto('/jogadores');
  await page.getByTestId('player-name').first().click();
  await expect(page.getByTestId('profile-name')).toHaveText(player.displayName);
  await expect(page.getByTestId('profile-season')).toContainText('100%');
  await expect(page.getByTestId('profile-career')).toContainText('Sem partidas oficiais ainda.');
});

async function serveHonours(page: Page, revokedReason = 'Lançado por engano.') {
  const hall = structuredClone(fixture('hall-of-fame.example.json')) as { revoked: { reason: string }[] };
  const revoked = hall.revoked[0];
  if (revoked) revoked.reason = revokedReason;
  const files = {
    hallOfFame: hall,
    rivalries: fixture('rivalries.example.json'),
    participants: participantsFixture,
  };
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    files: Object.fromEntries(
      Object.keys(files).map((key, i) => [key, { path: `${key}.json`, sha256: String(i).repeat(64) }]),
    ),
  });
  for (const [key, body] of Object.entries(files)) {
    await page.route(`**/data/${key}.json*`, (route) =>
      route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
    );
  }
}

test('hall of fame shows champions, weighted rankings and their composition', async ({ page }) => {
  await serveHonours(page);
  await page.goto('/hall-da-fama');
  await expect(page.getByTestId('podium')).toContainText('Jogador Exemplo');
  const champions = page.getByTestId('ranking-champions');
  await expect(champions).toContainText('5');
  await champions.getByRole('button', { name: /Jogador Exemplo/ }).click();
  await expect(champions.getByLabel('Composição')).toContainText('5★');
  await expect(page.getByText('Lançado por engano.')).toBeVisible();
});

test('rivalries explain the label with the numbers behind it', async ({ page }) => {
  await serveHonours(page);
  await page.goto('/rivalidades');
  await expect(page.getByTestId('rivalry-label')).toContainText('carrasco');
  await expect(page.getByTestId('rivalry')).toContainText('7');
  await expect(page.getByText('pelo menos 70% das vitórias')).toBeVisible();
});

test('revoked title reasons with XSS payloads are rendered as text (D10)', async ({ page }) => {
  const payload = '<img src=x onerror="window.__xss=1">';
  await serveHonours(page, payload);
  await page.goto('/hall-da-fama');
  await expect(page.getByText(payload, { exact: false })).toBeVisible();
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

test('home highlights the last champion with the final and the opponent', async ({ page }) => {
  await serveStats(page);
  await page.goto('/');
  await expect(page.getByTestId('champion-name')).toHaveText('Jogador Exemplo');
  await expect(page.getByTestId('champion-final')).toContainText('2 x 1');
});

test('tables show the knockout tree with the aggregate and the winner', async ({ page }) => {
  await serveResults(page);
  await page.goto('/tabelas');
  const tie = page.getByTestId('bracket-tie');
  await expect(tie).toHaveCount(1);
  await expect(tie).toContainText('pênaltis');
});

async function serveRegulation(page: Page, markdown?: string) {
  const regulations = structuredClone(fixture('regulations.example.json')) as {
    regulations: { markdown: string }[];
  };
  const first = regulations.regulations[0];
  if (markdown && first) first.markdown = markdown;
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    league: {
      name: 'Griffy Champions League',
      tagline: 'Todo domingo tem final',
      logoPath: null,
      instagram: 'griffy.fc',
    },
    currentSeason: seasonsFixture.seasons[0]?.id ?? null,
    files: {
      regulations: { path: 'regulations.json', sha256: 'c'.repeat(64) },
      seasons: { path: 'seasons.json', sha256: 'd'.repeat(64) },
    },
  });
  await page.route('**/data/regulations.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(regulations) }),
  );
  await page.route('**/data/seasons.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(seasonsFixture) }),
  );
}

test('regulation is rendered with its public version history', async ({ page }) => {
  await serveRegulation(page);
  await page.goto('/regulamento');
  await expect(page.getByTestId('regulation').getByRole('heading', { name: 'Jogo limpo' })).toBeVisible();
  await expect(page.getByTestId('regulation')).toContainText('4 minutos');
  await expect(page.getByTestId('regulation-history')).toContainText('Correção de digitação.');
});

test('regulation markdown is sanitized: scripts and handlers never run (D10)', async ({ page }) => {
  await serveRegulation(
    page,
    '# Regras\n\n<img src=x onerror="window.__xss=1"><script>window.__xss=2</script>\n\n[link](javascript:alert(1))',
  );
  await page.goto('/regulamento');
  await expect(page.getByTestId('regulation').getByRole('heading', { name: 'Regras' })).toBeVisible();
  await expect(page.getByTestId('regulation').locator('img, script')).toHaveCount(0);
  await expect(page.getByTestId('regulation').locator('a[href^="javascript"]')).toHaveCount(0);
  expect(await page.evaluate(() => (window as unknown as { __xss?: number }).__xss)).toBeUndefined();
});

test('home shows the league tagline from the brand settings', async ({ page }) => {
  await serveRegulation(page);
  await page.goto('/');
  await expect(page.getByTestId('league-tagline')).toHaveText('Todo domingo tem final');
  await expect(page.getByTestId('league-instagram').first()).toHaveAttribute(
    'href',
    'https://www.instagram.com/griffy.fc/',
  );
});

test('long names never overflow the screen and the prize is shown', async ({ page }) => {
  // Regression (02/12/2026): long player and club names pushed the games list past the edge of a phone.
  const long = 'Jogador Com Um Nome Muito Comprido Mesmo';
  const club = 'Paris Saint-Germain Football Club de Futebol';
  const seasons = structuredClone(seasonsFixture) as unknown as {
    seasons: { divisions: Record<string, unknown>[] }[];
  };
  const division = seasons.seasons[0]?.divisions[0] as {
    entrants: { displayName: string; club: string | null }[];
  };
  for (const entrant of division.entrants) {
    entrant.displayName = long;
    entrant.club = club;
  }
  Object.assign(division, {
    prize: {
      entryFeeCents: 1000,
      totalCents: 8000,
      championCents: 4000,
      runnerUpCents: 2400,
      administrationCents: 1600,
    },
  });
  await serveResults(page);
  await page.route('**/data/seasons.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(seasons) }),
  );
  for (const path of ['/jogos', '/campeonato', '/tabelas']) {
    await page.goto(path);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    expect(overflow, path).toBeLessThanOrEqual(0);
  }
  await page.goto('/campeonato');
  await expect(page.getByTestId('prize')).toContainText('R$ 40,00');
  await expect(page.getByTestId('entrant-name').first().getByTitle(long)).toBeVisible();
});

const teamsFixture = JSON.parse(
  readFileSync(new URL('../../../packages/contracts/fixtures/teams.example.json', import.meta.url), 'utf8'),
) as { teams: { id: string; name: string }[] };

test('clubs season shows schedule, squad rules, calendar link and the team page (M3, M4)', async ({
  page,
}) => {
  const data = structuredClone(seasonsFixture);
  const season = data.seasons[0] as unknown as Record<string, unknown> & {
    id: string;
    divisions: { entrants: { participantId: string; club: string | null }[] }[];
  };
  const team = teamsFixture.teams[0];
  if (!team) throw new Error('teams fixture changed');
  Object.assign(season, {
    modality: 'Clubs',
    schedule: {
      eventType: 'ShortTournament',
      toleranceMinutes: 10,
      maxIntervalMinutes: 10,
      matchMinutes: 20,
      rosterDeadlineHours: 2,
    },
    clubsRules: {
      minOnField: 5,
      minRoster: 6,
      maxRoster: 11,
      goalkeeperRequired: true,
      transferWindowStart: null,
      transferWindowEnd: null,
    },
  });
  const entrant = season.divisions[0]?.entrants[0];
  if (!entrant) throw new Error('seasons fixture changed');
  entrant.participantId = team.id;
  entrant.club = null;
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    currentSeason: season.id,
    files: {
      seasons: { path: 'seasons.json', sha256: 'b'.repeat(64) },
      teams: { path: 'teams.json', sha256: 'c'.repeat(64) },
      [`calendar:season:${season.id}`]: { path: `calendar/season-${season.id}.ics`, sha256: 'd'.repeat(64) },
    },
  });
  await page.route('**/data/seasons.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(data) }),
  );
  await page.route('**/data/teams.json*', (route) =>
    route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(teamsFixture) }),
  );

  await page.goto('/campeonato');
  await expect(page.getByTestId('event-type')).toContainText('Tiro curto');
  await expect(page.getByTestId('clubs-rules')).toContainText('Elenco de 6 a 11 jogadores.');
  await expect(page.getByTestId('clubs-rules')).toContainText('Inscrição no elenco até o início do evento.');
  await expect(page.getByTestId('calendar-season')).toHaveAttribute(
    'href',
    new RegExp(`/calendar/season-${season.id}\\.ics\\?v=d{16}$`),
  );

  await page.getByTestId('entrant-name').getByText(team.name).click();
  await expect(page.getByTestId('team-name')).toHaveText(team.name);
  await expect(page.getByTestId('team-roster')).toContainText('Capitão');
  await expect(page.getByTestId('team-roster')).toContainText('Goleiro');
});

test('clubs season with individual statistics shows rankings, team of the championship and career (M5)', async ({
  page,
}) => {
  const data = structuredClone(seasonsFixture);
  const season = data.seasons[0] as unknown as Record<string, unknown> & {
    id: string;
    divisions: { entrants: { participantId: string; club: string | null }[] }[];
  };
  const team = teamsFixture.teams[0];
  const keeper = participantsFixture.participants[0];
  if (!team || !keeper) throw new Error('fixtures changed');
  Object.assign(season, {
    modality: 'Clubs',
    clubsRules: {
      minOnField: null,
      minRoster: null,
      maxRoster: null,
      goalkeeperRequired: false,
      transferWindowStart: null,
      transferWindowEnd: null,
      individualStats: true,
    },
  });
  const entrant = season.divisions[0]?.entrants[0];
  if (!entrant) throw new Error('seasons fixture changed');
  entrant.participantId = team.id;
  entrant.club = null;
  const stats = structuredClone(fixture('stats.example.json')) as Record<string, unknown> & {
    seasons: Record<string, unknown>[];
  };
  const seasonStats = stats.seasons[0];
  if (!seasonStats) throw new Error('stats fixture changed');
  seasonStats.individual = {
    players: [
      { participantId: keeper.id, teamId: team.id, matches: 2, goals: 3, assists: 1, manOfTheMatch: 2 },
    ],
    goalkeepers: [{ participantId: keeper.id, teamId: team.id, matches: 2, goalsConceded: 1, average: 0.5 }],
    allStars: { source: 'organizer', players: [{ participantId: keeper.id, position: 'Goalkeeper' }] },
  };
  stats.clubsCareer = [
    { participantId: keeper.id, championships: 1, matches: 2, goals: 3, assists: 1, manOfTheMatch: 2 },
  ];
  const files = { seasons: data, teams: teamsFixture, stats, participants: participantsFixture };
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    currentSeason: season.id,
    files: Object.fromEntries(
      Object.keys(files).map((key, i) => [key, { path: `${key}.json`, sha256: String(i).repeat(64) }]),
    ),
  });
  for (const [key, body] of Object.entries(files)) {
    await page.route(`**/data/${key}.json*`, (route) =>
      route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify(body) }),
    );
  }

  await page.goto('/campeonato');
  await expect(page.getByTestId('clubs-rules')).toContainText('Estatísticas individuais');
  await expect(page.getByTestId('top-scorers')).toContainText(keeper.displayName);
  await expect(page.getByTestId('top-scorers')).toContainText('3');
  await expect(page.getByTestId('best-goalkeeper')).toContainText('0.50');
  await expect(page.getByTestId('all-stars')).toContainText('Escolhida pela organização');
  await expect(page.getByTestId('all-stars')).toContainText('Goleiro');

  await page.getByTestId('top-scorers').getByText(keeper.displayName).click();
  await expect(page.getByTestId('clubs-career')).toContainText('Craque da partida');
  await expect(page.getByTestId('clubs-career')).toContainText('3');
});

test('a season without individual statistics shows no individual highlights (D17)', async ({ page }) => {
  await serveStats(page);
  await page.goto('/campeonato');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(page.getByTestId('individual-highlights')).toHaveCount(0);
});
