import { createHmac } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { DatabaseSync, type SQLInputValue } from 'node:sqlite';
import type { D1Database, D1PreparedStatement, Deps, Env, R2Bucket, TurnstileOutcome } from '../src/env';
import { handle } from '../src/handler';

/** D1 stand-in over node:sqlite running the real migration (same SQL, same prepared statements). */
export function memoryD1(): D1Database & { raw: DatabaseSync } {
  const raw = new DatabaseSync(':memory:');
  raw.exec(readFileSync(new URL('../migrations/0001_inbox.sql', import.meta.url), 'utf8'));
  const statement = (sql: string, values: SQLInputValue[] = []): D1PreparedStatement & { exec(): void } => ({
    bind: (...next) => statement(sql, next),
    first: <T>() => Promise.resolve((raw.prepare(sql).get(...values) as T | undefined) ?? null),
    all: <T>() => Promise.resolve({ results: raw.prepare(sql).all(...values) as T[] }),
    run: () => Promise.resolve(raw.prepare(sql).run(...values)),
    exec: () => void raw.prepare(sql).run(...values),
  });
  return {
    raw,
    prepare: (sql) => statement(sql),
    batch: (list) => {
      raw.exec('BEGIN');
      try {
        for (const s of list) (s as D1PreparedStatement & { exec(): void }).exec();
        raw.exec('COMMIT');
      } catch (error) {
        raw.exec('ROLLBACK');
        throw error;
      }
      return Promise.resolve([]);
    },
  };
}

export function memoryR2(): R2Bucket & { objects: Map<string, ArrayBuffer> } {
  const objects = new Map<string, ArrayBuffer>();
  return {
    objects,
    put: (key, value) => Promise.resolve(void objects.set(key, value)),
    get: (key) => {
      const value = objects.get(key);
      return Promise.resolve(value ? { arrayBuffer: () => Promise.resolve(value) } : null);
    },
    delete: (keys) => Promise.resolve(void [keys].flat().forEach((k) => objects.delete(k))),
  };
}

export const material = 'test-only-inbox-hmac-material-01';
export const pullSecret = 'p'.repeat(48);
export const SEASON = '0193a000-0000-7000-8000-0000000000c1';
export const TEAM = '0193a000-0000-7000-8000-0000000000e1';
export const OTHER_TEAM = '0193a000-0000-7000-8000-0000000000e2';
export const ORIGIN = 'https://griffy.example.pages.dev';
export const NOW = Date.UTC(2026, 11, 3, 12, 0, 0);

export function sign(claims: Record<string, unknown>, secret = material): string {
  const payload = Buffer.from(JSON.stringify(claims)).toString('base64url');
  const mac = createHmac('sha256', Buffer.from(secret)).update(`v1.${payload}`).digest('base64url');
  return `v1.${payload}.${mac}`;
}

export function setup(
  options: {
    ipLimit?: number;
    env?: Partial<Pick<Env, 'TURNSTILE_SECRET' | 'ALLOWED_ORIGIN' | 'TURNSTILE_HOSTNAME'>>;
  } = {},
) {
  const db = memoryD1();
  const r2 = memoryR2();
  const ipCalls = new Map<string, number>();
  const env: Env = {
    DB: db,
    QUARANTINE: r2,
    IP_LIMITER: {
      limit: ({ key }) => {
        const n = (ipCalls.get(key) ?? 0) + 1;
        ipCalls.set(key, n);
        return Promise.resolve({ success: n <= (options.ipLimit ?? 10) });
      },
    },
    INVITE_KEYS: JSON.stringify({ k1: Buffer.from(material).toString('base64') }),
    PULL_TOKEN: pullSecret,
    TURNSTILE_SECRET: 'unused-in-tests',
    LOG_SALT: 'test-salt',
    ALLOWED_ORIGIN: ORIGIN,
    TURNSTILE_HOSTNAME: 'griffy.example.pages.dev',
    ...options.env,
  };
  let clock = NOW;
  let ids = 0;
  const human: TurnstileOutcome = { success: true, hostname: env.TURNSTILE_HOSTNAME, action: 'submit' };
  const deps: Deps & { turnstile: TurnstileOutcome; advance(ms: number): void } = {
    turnstile: human,
    now: () => clock,
    newId: () => `0193b000-0000-7000-8000-${String(++ids).padStart(12, '0')}`,
    verifyTurnstile(token) {
      return Promise.resolve(token === 'human' ? deps.turnstile : { success: false });
    },
    advance(ms) {
      clock += ms;
    },
  };
  const call = (path: string, init: RequestInit & { ip?: string } = {}) => {
    const headers = new Headers(init.headers);
    headers.set('CF-Connecting-IP', init.ip ?? '203.0.113.7');
    if (!headers.has('Origin')) headers.set('Origin', env.ALLOWED_ORIGIN);
    if (typeof init.body === 'string') headers.set('Content-Length', String(Buffer.byteLength(init.body)));
    return handle(new Request(`https://inbox.example${path}`, { ...init, headers }), env, deps);
  };
  const adminCall = (path: string, init: RequestInit = {}) =>
    handle(
      new Request(`https://inbox.example${path}`, {
        ...init,
        headers: {
          Authorization: `Bearer ${pullSecret}`,
          'Content-Type': 'application/json',
          ...init.headers,
        },
      }),
      env,
      deps,
    );
  return { db, r2, env, deps, call, adminCall };
}

export type Harness = ReturnType<typeof setup>;

export const inviteId = (n: number) => `0193a000-0000-7000-8000-0000000000${String(n).padStart(2, '0')}`;

export async function register(h: Harness, n: number, overrides: Record<string, unknown> = {}) {
  const invite = {
    id: inviteId(n),
    kind: 'captain',
    seasonId: SEASON,
    teamId: TEAM,
    expiresAt: NOW + 24 * 3600 * 1000,
    maxUses: 20,
    revokedAt: null,
    ...overrides,
  };
  const response = await h.adminCall('/v1/admin/invites', {
    method: 'PUT',
    body: JSON.stringify({ invites: [invite] }),
  });
  if (response.status !== 200) throw new Error(`register failed ${String(response.status)}`);
  return sign({
    kid: 'k1',
    inv: invite.id,
    kind: invite.kind,
    season: invite.seasonId,
    team: invite.teamId,
    exp: Math.floor((NOW + 24 * 3600 * 1000) / 1000),
  });
}

export const registration = (extra: Record<string, unknown> = {}) => ({
  kind: 'PlayerRegistration',
  seasonId: SEASON,
  teamId: TEAM,
  displayName: 'Lucas Silva',
  identityKind: 'Psn',
  gamertag: 'lucas_silva-10',
  platform: 'PS5',
  position: 'Forward',
  acceptedTerms: true,
  termsVersion: '2026-12-03',
  ...extra,
});

export const submit = (
  h: Harness,
  token: string,
  submission: unknown,
  turnstileToken: string | null = 'human',
  ip?: string,
) =>
  h.call('/v1/submissions', {
    method: 'POST',
    headers: { Authorization: `Invite ${token}`, 'Content-Type': 'application/json' },
    body: JSON.stringify(turnstileToken === null ? { submission } : { turnstileToken, submission }),
    ...(ip ? { ip } : {}),
  });

export const PNG = new Uint8Array([
  0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52,
]);

export async function upload(h: Harness, token: string, form: FormData) {
  const encoded = new Response(form);
  const contentType = encoded.headers.get('Content-Type') ?? '';
  const body = await encoded.arrayBuffer();
  return h.call('/v1/uploads', {
    method: 'POST',
    headers: {
      Authorization: `Invite ${token}`,
      'Content-Type': contentType,
      'Content-Length': String(body.byteLength),
    },
    body,
  });
}

export async function crest(
  h: Harness,
  token: string,
  bytes: Uint8Array<ArrayBuffer>,
  fileName: string,
  type: string,
  scope = { seasonId: SEASON, teamId: TEAM },
) {
  const form = new FormData();
  form.append('turnstileToken', 'human');
  form.append('payload', JSON.stringify({ kind: 'TeamCrest', ...scope }));
  form.append('file', new File([bytes], fileName, { type }));
  return upload(h, token, form);
}

export const count = (h: Harness, table: string) =>
  (h.db.raw.prepare(`SELECT COUNT(*) AS n FROM ${table}`).get() as { n: number }).n;
