import { readFileSync } from 'node:fs';
import { expect, test, type Page, type Request } from '@playwright/test';

/**
 * MVP 2 (M7/M8): invite page against a mocked inbox Worker and a Turnstile stub. The signature is not checked by the
 * page (the Worker does it), so the tests use a fixed fake signature.
 */
const fixture = (name: string) =>
  JSON.parse(
    readFileSync(new URL(`../../../packages/contracts/fixtures/${name}`, import.meta.url), 'utf8'),
  ) as Record<string, unknown>;

const INBOX = 'https://inbox.test';
const SEASON = '0193a000-0000-7000-8000-0000000000c1';
const TEAM = '0193a000-0000-7000-8000-0000000000e1';
const PLAYER = '0193a000-0000-7000-8000-0000000000aa';
const OPPONENT = '0193a000-0000-7000-8000-0000000000ab';
const MATCH = '0196f3a0-0000-7000-8000-000000000901';

function token(kind: 'captain' | 'player' | 'competitor', team: string, expInDays = 7) {
  const claims = {
    kid: 'k1',
    inv: '0196f3a0-0000-7000-8000-0000000000f1',
    kind,
    season: SEASON,
    team,
    exp: Math.floor(Date.now() / 1000) + expInDays * 86_400,
  };
  const b64 = Buffer.from(JSON.stringify(claims)).toString('base64url');
  return `v1.${b64}.${Buffer.alloc(32, 7).toString('base64url')}`;
}

const cors = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
  'Access-Control-Allow-Headers': 'authorization, content-type',
};

interface Setup {
  publicWrite?: boolean;
  schedule?: Record<string, unknown>;
  matchAt?: Date;
  status?: { code: number; body: unknown };
}

async function setup(page: Page, options: Setup = {}) {
  const seasons = structuredClone(fixture('seasons.example.json')) as {
    seasons: (Record<string, unknown> & { divisions: { entrants: { participantId: string }[] }[] })[];
  };
  const season = seasons.seasons[0];
  if (!season) throw new Error('seasons fixture changed');
  Object.assign(season, {
    status: 'InProgress',
    schedule: {
      eventType: 'MultiDay',
      toleranceMinutes: 15,
      maxIntervalMinutes: 10,
      matchMinutes: 20,
      rosterDeadlineHours: 0,
      ...options.schedule,
    },
  });
  const participants = fixture('participants.example.json');
  const teams = fixture('teams.example.json');
  const matches = fixture('matches.example.json') as { matches: Record<string, unknown>[] };
  const template = matches.matches[0];
  if (!template) throw new Error('matches fixture changed');
  // Only the match of the test is pending (the fixture's own scheduled match would be a second item).
  matches.matches = matches.matches.filter((m) => m.state !== 'Scheduled');
  matches.matches.push({
    ...template,
    id: MATCH,
    homeId: PLAYER,
    awayId: OPPONENT,
    state: 'Scheduled',
    homeGoals: null,
    awayGoals: null,
    history: [],
    scheduledAt: (options.matchAt ?? new Date(Date.now() + 30 * 60_000)).toISOString(),
  });
  const files = { seasons, participants, teams, matches };
  await page.route('**/data/manifest.json*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        schemaVersion: 1,
        generatedAt: '2026-12-03T12:00:00+00:00',
        league: { name: 'Griffy Champions League', tagline: null, logoPath: null, instagram: null },
        currentSeason: SEASON,
        ...(options.publicWrite === false
          ? {}
          : { publicWrite: { inboxUrl: INBOX, turnstileSiteKey: '0x4AAAAAAAtest-key' } }),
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
  // Turnstile stub: hands out a token at once and again after every reset.
  await page.route('https://challenges.cloudflare.com/turnstile/v0/api.js*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'text/javascript',
      body: `let o;window.turnstile={render:(e,x)=>{o=x;setTimeout(()=>x.callback('human-ok'),0);return 'w1'},reset:()=>setTimeout(()=>o.callback('human-ok'),0),remove:()=>{}};`,
    }),
  );

  const sent: Request[] = [];
  await page.route(`${INBOX}/**`, async (route) => {
    const request = route.request();
    if (request.method() === 'OPTIONS') return route.fulfill({ status: 204, headers: cors });
    const path = new URL(request.url()).pathname;
    if (path === '/v1/status') {
      const status = options.status ?? {
        code: 200,
        body: {
          receipts: [
            {
              id: '0196f3a0-0000-7000-8000-0000000000b1',
              kind: 'PlayerRegistration',
              label: 'Novato',
              status: 'pending',
              reason: null,
              createdAt: Date.now() - 60_000,
            },
            {
              id: '0196f3a0-0000-7000-8000-0000000000b2',
              kind: 'PlayerRegistration',
              label: 'Repetido',
              status: 'rejected',
              reason: 'Já joga em outro time.',
              createdAt: Date.now() - 120_000,
            },
          ],
          registrationClosesAt: Date.now() + 86_400_000,
        },
      };
      return route.fulfill({
        status: status.code,
        contentType: 'application/json',
        headers: cors,
        body: JSON.stringify(status.body),
      });
    }
    sent.push(request);
    if (path === '/v1/player-invites') {
      return route.fulfill({
        status: 201,
        contentType: 'application/json',
        headers: cors,
        body: JSON.stringify({ token: token('player', TEAM), expiresAt: Date.now() + 86_400_000 }),
      });
    }
    return route.fulfill({
      status: 202,
      contentType: 'application/json',
      headers: cors,
      body: JSON.stringify({ id: '0196f3a0-0000-7000-8000-0000000000c9', status: 'pending' }),
    });
  });
  return sent;
}

test('captain sees the squad status, registers a player and creates the players link (M7)', async ({
  page,
}) => {
  const sent = await setup(page);
  await page.goto(`/convite#${token('captain', TEAM)}`);
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Time Exemplo');
  const squad = page.getByTestId('squad-status');
  await expect(squad).toContainText('Apto');
  await expect(squad).toContainText('Novato');
  await expect(squad).toContainText('Pendente');
  await expect(squad).toContainText('Recusado');
  await expect(squad).toContainText('Motivo: Já joga em outro time.');

  await page.getByLabel('Nome no site').fill('Craque Novo');
  await page.getByLabel('ID no jogo').fill('craque_novo');
  await page.getByLabel('Posição').selectOption('Forward');
  const send = page.getByRole('button', { name: 'Enviar inscrição' });
  await expect(send).toBeDisabled();
  await page.getByLabel('Li e aceito os termos de inscrição').check();
  await send.click();
  await expect(page.getByText('Inscrição enviada.')).toBeVisible();
  const registration = sent.find((r) => r.url().endsWith('/v1/submissions'));
  expect(registration?.headers().authorization).toMatch(/^Invite v1\./);
  expect(registration?.postDataJSON()).toMatchObject({
    turnstileToken: 'human-ok',
    submission: {
      kind: 'PlayerRegistration',
      seasonId: SEASON,
      teamId: TEAM,
      displayName: 'Craque Novo',
      gamertag: 'craque_novo',
      platform: 'PS5',
      position: 'Forward',
      acceptedTerms: true,
    },
  });

  await page.getByRole('button', { name: 'Gerar link dos jogadores' }).click();
  await expect(page.getByTestId('player-link').getByRole('textbox')).toHaveValue(/\/convite#v1\./);
});

test('player link refuses registration after the deadline (M7)', async ({ page }) => {
  await setup(page, {
    status: { code: 200, body: { receipts: [], registrationClosesAt: Date.now() - 1000 } },
  });
  await page.goto(`/convite#${token('player', TEAM)}`);
  await expect(page.getByTestId('registration-closed')).toBeVisible();
  await expect(page.getByTestId('registration-form')).toHaveCount(0);
});

test('revoked or forged link shows no form (M7)', async ({ page }) => {
  await setup(page, { status: { code: 401, body: { error: 'unauthorized' } } });
  await page.goto(`/convite#${token('captain', TEAM)}`);
  await expect(page.getByRole('heading', { name: 'Este link não vale mais' })).toBeVisible();
  await expect(page.getByTestId('registration-form')).toHaveCount(0);

  await page.goto('/convite#v1.lixo.lixo');
  await expect(page.getByRole('heading', { name: 'Este link não vale mais' })).toBeVisible();
});

test('expired link is refused before any call (M7)', async ({ page }) => {
  await setup(page);
  await page.goto(`/convite#${token('captain', TEAM, -1)}`);
  await expect(page.getByRole('heading', { name: 'Este link não vale mais' })).toBeVisible();
});

test('without public write configured the page says so (ADR-007)', async ({ page }) => {
  await setup(page, { publicWrite: false });
  await page.goto(`/convite#${token('captain', TEAM)}`);
  await expect(page.getByRole('heading', { name: 'Envios pelo site desativados' })).toBeVisible();
});

test('participant checks in inside the window and sends the result with the print (M8)', async ({ page }) => {
  const sent = await setup(page, {
    schedule: { checkInMinutes: 60, competitorResults: true },
    matchAt: new Date(Date.now() - 5 * 60_000),
  });
  await page.goto(`/convite#${token('competitor', PLAYER)}`);
  const match = page.getByTestId('invite-match');
  await expect(match).toBeVisible();
  await match.getByRole('button', { name: 'Fazer check-in' }).click();
  await expect(page.getByText('Check-in enviado.')).toBeVisible();
  expect(sent.find((r) => r.url().endsWith('/v1/submissions'))?.postDataJSON()).toMatchObject({
    submission: { kind: 'CheckIn', seasonId: SEASON, teamId: PLAYER, matchId: MATCH },
  });

  const form = page.getByTestId('result-form');
  const fields = form.getByRole('textbox');
  await fields.nth(0).fill('2');
  await fields.nth(1).fill('1');
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==',
    'base64',
  );
  await form
    .locator('input[type=file]')
    .setInputFiles({ name: 'print.png', mimeType: 'image/png', buffer: png });
  await form.getByRole('button', { name: 'Enviar resultado' }).click();
  await expect(page.getByText('Resultado enviado.')).toBeVisible();
  const upload = sent.find((r) => r.url().endsWith('/v1/uploads'));
  const body = upload?.postData() ?? '';
  expect(body).toContain('"kind":"MatchResult"');
  expect(body).toContain('"homeGoals":2');
  expect(body).toContain('human-ok');
});

test('check-in stays closed outside the window (M8)', async ({ page }) => {
  await setup(page, {
    schedule: { checkInMinutes: 60 },
    matchAt: new Date(Date.now() + 3 * 60 * 60_000),
  });
  await page.goto(`/convite#${token('competitor', PLAYER)}`);
  await expect(page.getByRole('button', { name: 'Fazer check-in' })).toBeDisabled();
  await expect(page.getByTestId('result-form')).toHaveCount(0);
});
