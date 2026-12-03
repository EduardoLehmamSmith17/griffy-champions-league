import { z } from 'zod';
import {
  inviteAllows,
  inviteKindSchema,
  submissionEnvelopeSchema,
  teamCrestSchema,
  type InviteClaims,
  type SubmissionKind,
} from '@griffy/contracts';
import { clientTag, sameSecret, verifyInvite } from './crypto';
import type { Deps, Env } from './env';
import { MAX_IMAGE_BYTES, sniffImage } from './images';

/** ADR-007 limits. */
export const LIMITS = {
  jsonBytes: 32 * 1024,
  multipartBytes: MAX_IMAGE_BYTES + 64 * 1024,
  perInvitePerHour: 30,
  queuePage: 100,
  submissionRetentionMs: 30 * 24 * 60 * 60 * 1000,
  logRetentionMs: 90 * 24 * 60 * 60 * 1000,
};

const HOUR = 60 * 60 * 1000;

const securityHeaders = {
  'Content-Type': 'application/json; charset=utf-8',
  'Cache-Control': 'no-store',
  'X-Content-Type-Options': 'nosniff',
  'Content-Security-Policy': "default-src 'none'; frame-ancestors 'none'",
  'Referrer-Policy': 'no-referrer',
};

function cors(env: Env): Record<string, string> {
  return {
    'Access-Control-Allow-Origin': env.ALLOWED_ORIGIN,
    'Access-Control-Allow-Methods': 'POST, OPTIONS',
    'Access-Control-Allow-Headers': 'authorization, content-type',
    'Access-Control-Max-Age': '600',
    Vary: 'Origin',
  };
}

/** Same generic body for every refusal of a kind: the caller never learns which check failed. */
const json = (status: number, body: unknown, extra: Record<string, string> = {}) =>
  new Response(JSON.stringify(body), { status, headers: { ...securityHeaders, ...extra } });

const refuse = (env: Env, status: number, error: string) => json(status, { error }, cors(env));

const clientIp = (request: Request) => request.headers.get('CF-Connecting-IP') ?? 'unknown';

interface InviteRow {
  id: string;
  kind: string;
  season_id: string;
  team_id: string;
  expires_at: number;
  max_uses: number;
  uses: number;
  revoked_at: number | null;
}

export async function handle(request: Request, env: Env, deps: Deps): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname.startsWith('/v1/admin/')) return admin(request, url, env);

  const origin = request.headers.get('Origin');
  if (origin !== null && origin !== env.ALLOWED_ORIGIN) return json(403, { error: 'forbidden' });
  if (request.method === 'OPTIONS') return new Response(null, { status: 204, headers: cors(env) });

  const route =
    request.method === 'POST' && url.pathname === '/v1/submissions'
      ? 'json'
      : request.method === 'POST' && url.pathname === '/v1/submissions/team-crest'
        ? 'crest'
        : null;
  if (!route) return json(404, { error: 'not_found' });

  const length = Number(request.headers.get('Content-Length') ?? 'NaN');
  if (!Number.isFinite(length) || length > (route === 'json' ? LIMITS.jsonBytes : LIMITS.multipartBytes))
    return refuse(env, 413, 'too_large');

  // 1. Per IP, before touching storage.
  const ip = clientIp(request);
  if (!(await env.IP_LIMITER.limit({ key: `ip:${ip}` })).success) return refuse(env, 429, 'rate_limited');

  // 2. Signed invite (signature, key id, schema, expiry).
  const auth = request.headers.get('Authorization') ?? '';
  const claims = auth.startsWith('Invite ')
    ? await verifyInvite(auth.slice(7), env.INVITE_KEYS, deps.now())
    : null;
  if (!claims) return refuse(env, 401, 'unauthorized');

  const client = await clientTag(ip, env.LOG_SALT, deps.now());
  const action = route === 'json' ? 'submit' : 'crest';
  const log = (result: string) =>
    env.DB.prepare('INSERT INTO invite_uses (invite_id, at, action, result, client) VALUES (?, ?, ?, ?, ?)')
      .bind(claims.inv, deps.now(), action, result, client)
      .run();

  // 3. Registered, not revoked, not used up, same scope as signed.
  const invite = await env.DB.prepare('SELECT * FROM invites WHERE id = ?')
    .bind(claims.inv)
    .first<InviteRow>();
  if (
    !invite ||
    !sameScope(invite, claims) ||
    invite.revoked_at !== null ||
    invite.expires_at <= deps.now() ||
    invite.uses >= invite.max_uses
  ) {
    await log('unauthorized');
    return refuse(env, 401, 'unauthorized');
  }

  // 4. Per invite.
  const recent = await env.DB.prepare('SELECT COUNT(*) AS n FROM invite_uses WHERE invite_id = ? AND at > ?')
    .bind(claims.inv, deps.now() - HOUR)
    .first<{ n: number }>();
  if ((recent?.n ?? 0) >= LIMITS.perInvitePerHour) {
    await log('rate_limited');
    return refuse(env, 429, 'rate_limited');
  }

  // 5. Body, Turnstile, schema and scope.
  const parsed = route === 'json' ? await readJson(request) : await readCrest(request);
  if (!parsed.turnstileToken) {
    await log('turnstile');
    return refuse(env, 403, 'turnstile');
  }
  const human = await deps.verifyTurnstile(parsed.turnstileToken, ip, env);
  if (!human.success || human.hostname !== env.TURNSTILE_HOSTNAME || human.action !== 'submit') {
    await log('turnstile');
    return refuse(env, 403, 'turnstile');
  }
  if (!parsed.ok) {
    await log('invalid');
    return refuse(env, 400, 'invalid');
  }
  const { submission } = parsed;
  const allowed = inviteAllows[claims.kind] as readonly SubmissionKind[];
  if (
    !allowed.includes(submission.kind) ||
    submission.seasonId !== claims.season ||
    submission.teamId !== claims.team
  ) {
    await log('out_of_scope');
    return refuse(env, 401, 'unauthorized');
  }

  // 6. Into the isolated queue (image to the private quarantine bucket).
  const id = deps.newId();
  let imageKey: string | null = null;
  if (parsed.image) {
    imageKey = `quarantine/${id}`;
    await env.QUARANTINE.put(imageKey, parsed.image.bytes, {
      httpMetadata: { contentType: parsed.image.type },
    });
  }
  await env.DB.batch([
    env.DB.prepare(
      'INSERT INTO submissions (id, invite_id, kind, payload, image_key, created_at) VALUES (?, ?, ?, ?, ?, ?)',
    ).bind(id, claims.inv, submission.kind, JSON.stringify(submission), imageKey, deps.now()),
    env.DB.prepare('UPDATE invites SET uses = uses + 1 WHERE id = ?').bind(claims.inv),
    env.DB.prepare(
      'INSERT INTO invite_uses (invite_id, at, action, result, client) VALUES (?, ?, ?, ?, ?)',
    ).bind(claims.inv, deps.now(), action, 'accepted', client),
  ]);
  return json(202, { id, status: 'pending' }, cors(env));
}

const sameScope = (row: InviteRow, claims: InviteClaims) =>
  row.kind === claims.kind && row.season_id === claims.season && row.team_id === claims.team;

type Parsed =
  | {
      ok: true;
      turnstileToken: string | null;
      submission: { kind: SubmissionKind; seasonId: string; teamId: string };
      image?: { bytes: ArrayBuffer; type: string };
    }
  | { ok: false; turnstileToken: string | null };

async function readJson(request: Request): Promise<Parsed> {
  let body: unknown;
  try {
    body = JSON.parse(await request.text());
  } catch {
    return { ok: false, turnstileToken: null };
  }
  const token = turnstileOf(body);
  const envelope = submissionEnvelopeSchema.safeParse(body);
  return envelope.success
    ? { ok: true, turnstileToken: token, submission: envelope.data.submission }
    : { ok: false, turnstileToken: token };
}

async function readCrest(request: Request): Promise<Parsed> {
  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return { ok: false, turnstileToken: null };
  }
  const token = form.get('turnstileToken');
  const turnstileToken = typeof token === 'string' && token.length > 0 && token.length <= 2048 ? token : null;
  const file = form.get('file');
  const scope = teamCrestSchema.safeParse({
    kind: 'TeamCrest',
    seasonId: form.get('seasonId'),
    teamId: form.get('teamId'),
  });
  const known = new Set(['turnstileToken', 'file', 'seasonId', 'teamId']);
  if (!scope.success || typeof file === 'string' || !file || [...form.keys()].some((k) => !known.has(k)))
    return { ok: false, turnstileToken };
  if (file.size === 0 || file.size > MAX_IMAGE_BYTES) return { ok: false, turnstileToken };
  const bytes = await file.arrayBuffer();
  const type = sniffImage(new Uint8Array(bytes));
  if (!type) return { ok: false, turnstileToken };
  return { ok: true, turnstileToken, submission: scope.data, image: { bytes, type } };
}

function turnstileOf(body: unknown): string | null {
  if (!body || typeof body !== 'object' || !('turnstileToken' in body)) return null;
  const token = (body as { turnstileToken: unknown }).turnstileToken;
  return typeof token === 'string' && token.length > 0 && token.length <= 2048 ? token : null;
}

const remoteInviteSchema = z.strictObject({
  id: z.uuid(),
  kind: inviteKindSchema,
  seasonId: z.uuid(),
  teamId: z.uuid(),
  expiresAt: z.number().int().positive(),
  maxUses: z.number().int().min(1).max(100),
  revokedAt: z.number().int().positive().nullable(),
});

const invitesBodySchema = z.strictObject({ invites: z.array(remoteInviteSchema).min(1).max(200) });
const ackBodySchema = z.strictObject({ ids: z.array(z.uuid()).min(1).max(LIMITS.queuePage) });

interface SubmissionRow {
  id: string;
  invite_id: string;
  kind: string;
  payload: string;
  image_key: string | null;
  created_at: number;
}

/** Pull channel of the local admin. Wrong or missing token looks like a missing route (404). */
async function admin(request: Request, url: URL, env: Env): Promise<Response> {
  const auth = request.headers.get('Authorization') ?? '';
  const token = auth.startsWith('Bearer ') ? auth.slice(7) : '';
  if (!env.PULL_TOKEN || env.PULL_TOKEN.length < 32 || !(await sameSecret(token, env.PULL_TOKEN)))
    return json(404, { error: 'not_found' });

  const path = url.pathname;
  if (request.method === 'PUT' && path === '/v1/admin/invites') {
    const body = invitesBodySchema.safeParse(await request.json().catch(() => null));
    if (!body.success) return json(400, { error: 'invalid' });
    await env.DB.batch(
      body.data.invites.map((i) =>
        env.DB.prepare(
          `INSERT INTO invites (id, kind, season_id, team_id, expires_at, max_uses, revoked_at) VALUES (?, ?, ?, ?, ?, ?, ?)
           ON CONFLICT (id) DO UPDATE SET expires_at = excluded.expires_at, max_uses = excluded.max_uses, revoked_at = excluded.revoked_at`,
        ).bind(i.id, i.kind, i.seasonId, i.teamId, i.expiresAt, i.maxUses, i.revokedAt),
      ),
    );
    return json(200, { registered: body.data.invites.length });
  }

  if (request.method === 'GET' && path === '/v1/admin/queue') {
    const rows = await env.DB.prepare('SELECT * FROM submissions ORDER BY created_at LIMIT ?')
      .bind(LIMITS.queuePage)
      .all<SubmissionRow>();
    return json(200, {
      items: rows.results.map((r) => ({
        id: r.id,
        inviteId: r.invite_id,
        kind: r.kind,
        payload: r.payload,
        hasImage: r.image_key !== null,
        createdAt: r.created_at,
      })),
    });
  }

  const image = /^\/v1\/admin\/images\/([0-9a-f-]{36})$/.exec(path);
  if (request.method === 'GET' && image) {
    const object = await env.QUARANTINE.get(`quarantine/${image[1] ?? ''}`);
    if (!object) return json(404, { error: 'not_found' });
    return new Response(await object.arrayBuffer(), {
      headers: { ...securityHeaders, 'Content-Type': 'application/octet-stream' },
    });
  }

  if (request.method === 'POST' && path === '/v1/admin/ack') {
    const body = ackBodySchema.safeParse(await request.json().catch(() => null));
    if (!body.success) return json(400, { error: 'invalid' });
    await removeSubmissions(env, body.data.ids);
    return json(200, { removed: body.data.ids.length });
  }

  return json(404, { error: 'not_found' });
}

async function removeSubmissions(env: Env, ids: string[]) {
  if (ids.length === 0) return;
  await env.QUARANTINE.delete(ids.map((id) => `quarantine/${id}`));
  await env.DB.batch(ids.map((id) => env.DB.prepare('DELETE FROM submissions WHERE id = ?').bind(id)));
}

/** Daily retention job: 30 days for submissions never pulled, 90 days for the usage log. */
export async function cleanup(env: Env, now: number) {
  const old = await env.DB.prepare('SELECT id FROM submissions WHERE created_at < ? LIMIT 500')
    .bind(now - LIMITS.submissionRetentionMs)
    .all<{ id: string }>();
  await removeSubmissions(
    env,
    old.results.map((r) => r.id),
  );
  await env.DB.prepare('DELETE FROM invite_uses WHERE at < ?')
    .bind(now - LIMITS.logRetentionMs)
    .run();
}
