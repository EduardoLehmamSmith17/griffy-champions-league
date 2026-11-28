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
  league: { name: leagueName },
  currentSeason: null,
  files: {},
});

async function serveManifest(page: Page, body: unknown | null) {
  await page.route('**/data/manifest.json', (route) =>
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
  ...extra,
});

async function servePlayers(page: Page, participants: unknown[]) {
  await serveManifest(page, {
    ...manifest('Griffy Champions League'),
    files: { participants: { path: 'participants.json', sha256: 'a'.repeat(64) } },
  });
  await page.route('**/data/participants.json', (route) =>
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
