import { z } from 'zod';
import {
  inviteAllows,
  inviteKindSchema,
  playerInviteRequestSchema,
  receiptLabel,
  receiptStatusSchema,
  submissionEnvelopeSchema,
  uploadPayloadSchema,
  type InviteClaims,
  type Submission,
  type SubmissionKind,
} from '@griffy/contracts';
import { clientTag, sameSecret, signInvite, verifyInvite } from './crypto';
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
  receiptRetentionMs: 90 * 24 * 60 * 60 * 1000,
  statusPage: 200,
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
    'Access-Control-Allow-Methods': 'GET, POST, OPTIONS',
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
  parent_id: string | null;
  season_id: string;
  team_id: string;
  expires_at: number;
  max_uses: number;
  uses: number;
  revoked_at: number | null;
  registration_closes_at: number | null;
}

type Route = 'submit' | 'upload' | 'player-invite' | 'status';

const ROUTES: Record<string, { method: string; route: Route }> = {
  '/v1/submissions': { method: 'POST', route: 'submit' },
  '/v1/uploads': { method: 'POST', route: 'upload' },
  '/v1/player-invites': { method: 'POST', route: 'player-invite' },
  '/v1/status': { method: 'GET', route: 'status' },
};

interface Gate {
  claims: InviteClaims;
  invite: InviteRow;
  ip: string;
  log(result: string): Promise<unknown>;
}

export async function handle(request: Request, env: Env, deps: Deps): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname.startsWith('/v1/admin/')) return admin(request, url, env, deps);

  const origin = request.headers.get('Origin');
  if (origin !== null && origin !== env.ALLOWED_ORIGIN) return json(403, { error: 'forbidden' });
  if (request.method === 'OPTIONS') return new Response(null, { status: 204, headers: cors(env) });

  const match = Object.hasOwn(ROUTES, url.pathname) ? ROUTES[url.pathname] : undefined;
  if (!match || match.method !== request.method) return json(404, { error: 'not_found' });
  const { route } = match;

  if (route !== 'status') {
    const length = Number(request.headers.get('Content-Length') ?? 'NaN');
    const max = route === 'upload' ? LIMITS.multipartBytes : LIMITS.jsonBytes;
    if (!Number.isFinite(length) || length > max) return refuse(env, 413, 'too_large');
  }

  const gate = await open(request, env, deps, route);
  if (gate instanceof Response) return gate;

  if (route === 'status') return status(env, gate);
  if (route === 'player-invite') return playerInvite(request, env, deps, gate);

  // Body, Turnstile, schema and scope.
  const parsed = route === 'submit' ? await readJson(request) : await readUpload(request);
  const human = await turnstile(env, deps, gate, parsed.turnstileToken);
  if (human) return human;
  if (!parsed.ok) {
    await gate.log('invalid');
    return refuse(env, 400, 'invalid');
  }
  const { submission } = parsed;
  if (!inScope(gate.claims, submission.kind, submission)) {
    await gate.log('out_of_scope');
    return refuse(env, 401, 'unauthorized');
  }
  if (
    submission.kind === 'PlayerRegistration' &&
    gate.invite.registration_closes_at !== null &&
    deps.now() >= gate.invite.registration_closes_at
  ) {
    await gate.log('closed');
    return refuse(env, 403, 'closed');
  }

  const id = await enqueue(
    env,
    deps,
    gate,
    submission.kind,
    submission,
    receiptLabel(submission),
    parsed.image,
  );
  return json(202, { id, status: 'pending' }, cors(env));
}

/** IP limit, signed invite, registry (active, scope, parent, uses) and the per-invite limit, in this order. */
async function open(request: Request, env: Env, deps: Deps, route: Route): Promise<Gate | Response> {
  const ip = clientIp(request);
  if (!(await env.IP_LIMITER.limit({ key: `ip:${ip}` })).success) return refuse(env, 429, 'rate_limited');

  const auth = request.headers.get('Authorization') ?? '';
  const claims = auth.startsWith('Invite ')
    ? await verifyInvite(auth.slice(7), env.INVITE_KEYS, deps.now())
    : null;
  if (!claims) return refuse(env, 401, 'unauthorized');

  const client = await clientTag(ip, env.LOG_SALT, deps.now());
  const log = (result: string) =>
    env.DB.prepare('INSERT INTO invite_uses (invite_id, at, action, result, client) VALUES (?, ?, ?, ?, ?)')
      .bind(claims.inv, deps.now(), route, result, client)
      .run();

  const invite = await env.DB.prepare('SELECT * FROM invites WHERE id = ?')
    .bind(claims.inv)
    .first<InviteRow>();
  const reading = route === 'status';
  if (
    !invite ||
    !sameScope(invite, claims) ||
    !active(invite, deps.now()) ||
    (!reading && invite.uses >= invite.max_uses)
  ) {
    await log('unauthorized');
    return refuse(env, 401, 'unauthorized');
  }
  if (invite.parent_id !== null) {
    const parent = await env.DB.prepare('SELECT * FROM invites WHERE id = ?')
      .bind(invite.parent_id)
      .first<InviteRow>();
    if (!parent || parent.kind !== 'captain' || !active(parent, deps.now())) {
      await log('unauthorized');
      return refuse(env, 401, 'unauthorized');
    }
  }

  if (!reading) {
    const recent = await env.DB.prepare(
      "SELECT COUNT(*) AS n FROM invite_uses WHERE invite_id = ? AND at > ? AND action <> 'status'",
    )
      .bind(claims.inv, deps.now() - HOUR)
      .first<{ n: number }>();
    if ((recent?.n ?? 0) >= LIMITS.perInvitePerHour) {
      await log('rate_limited');
      return refuse(env, 429, 'rate_limited');
    }
  }
  return { claims, invite, ip, log };
}

const active = (row: InviteRow, now: number) => row.revoked_at === null && row.expires_at > now;

const sameScope = (row: InviteRow, claims: InviteClaims) =>
  row.kind === claims.kind && row.season_id === claims.season && row.team_id === claims.team;

function inScope(claims: InviteClaims, kind: SubmissionKind, scope: { seasonId: string; teamId: string }) {
  const allowed = inviteAllows[claims.kind] as readonly SubmissionKind[];
  return allowed.includes(kind) && scope.seasonId === claims.season && scope.teamId === claims.team;
}

/** Cloudflare's documented Turnstile test secrets (always pass, always fail, token spent). */
const TURNSTILE_TEST_SECRET = /^[123]x0{31}AA$/;

/** True for the local test mode: a test secret and a site on http loopback (never a deployed Worker). */
export function localTestMode(env: Pick<Env, 'TURNSTILE_SECRET' | 'ALLOWED_ORIGIN'>): boolean {
  return (
    TURNSTILE_TEST_SECRET.test(env.TURNSTILE_SECRET) &&
    /^http:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/.test(env.ALLOWED_ORIGIN)
  );
}

async function turnstile(env: Env, deps: Deps, gate: Gate, token: string | null): Promise<Response | null> {
  if (TURNSTILE_TEST_SECRET.test(env.TURNSTILE_SECRET) && !localTestMode(env)) {
    // A test secret on a public site would let any bot through: refuse everything instead.
    await gate.log('turnstile');
    return refuse(env, 403, 'turnstile');
  }
  if (!token) {
    await gate.log('turnstile');
    return refuse(env, 403, 'turnstile');
  }
  const human = await deps.verifyTurnstile(token, gate.ip, env);
  // Cloudflare test secrets never report the action; they are accepted only by a Worker serving a loopback site.
  const actionOk = human.action === 'submit' || (localTestMode(env) && human.action === undefined);
  if (!human.success || human.hostname !== env.TURNSTILE_HOSTNAME || !actionOk) {
    await gate.log('turnstile');
    return refuse(env, 403, 'turnstile');
  }
  return null;
}

/** Into the isolated queue (image to the private quarantine bucket), with a receipt for the sender. */
async function enqueue(
  env: Env,
  deps: Deps,
  gate: Gate,
  kind: SubmissionKind,
  payload: unknown,
  label: string,
  image?: { bytes: ArrayBuffer; type: string },
): Promise<string> {
  const id = deps.newId();
  const now = deps.now();
  let imageKey: string | null = null;
  if (image) {
    imageKey = `quarantine/${id}`;
    await env.QUARANTINE.put(imageKey, image.bytes, { httpMetadata: { contentType: image.type } });
  }
  const client = await clientTag(gate.ip, env.LOG_SALT, now);
  await env.DB.batch([
    env.DB.prepare(
      'INSERT INTO submissions (id, invite_id, kind, payload, image_key, created_at) VALUES (?, ?, ?, ?, ?, ?)',
    ).bind(id, gate.claims.inv, kind, JSON.stringify(payload), imageKey, now),
    env.DB.prepare(
      `INSERT INTO receipts (id, invite_id, season_id, team_id, kind, label, status, reason, created_at, updated_at)
       VALUES (?, ?, ?, ?, ?, ?, 'pending', NULL, ?, ?)`,
    ).bind(id, gate.claims.inv, gate.claims.season, gate.claims.team, kind, label, now, now),
    env.DB.prepare('UPDATE invites SET uses = uses + 1 WHERE id = ?').bind(gate.claims.inv),
    env.DB.prepare(
      'INSERT INTO invite_uses (invite_id, at, action, result, client) VALUES (?, ?, ?, ?, ?)',
    ).bind(gate.claims.inv, now, kind, 'accepted', client),
  ]);
  return id;
}

/**
 * Captain creates the players link: a player invite for the same team and championship, valid at most until the
 * captain invite, signed with the captain's key id. The local API learns it on the next pull (PlayerInvite item).
 */
async function playerInvite(request: Request, env: Env, deps: Deps, gate: Gate): Promise<Response> {
  let body: unknown;
  try {
    body = JSON.parse(await request.text());
  } catch {
    body = null;
  }
  const parsed = playerInviteRequestSchema.safeParse(body);
  const human = await turnstile(
    env,
    deps,
    gate,
    parsed.success ? parsed.data.turnstileToken : turnstileOf(body),
  );
  if (human) return human;
  if (!parsed.success) {
    await gate.log('invalid');
    return refuse(env, 400, 'invalid');
  }
  if (gate.claims.kind !== 'captain') {
    await gate.log('out_of_scope');
    return refuse(env, 401, 'unauthorized');
  }
  const inv = deps.newId();
  const claims: InviteClaims = { ...gate.claims, inv, kind: 'player' };
  const token = await signInvite(claims, env.INVITE_KEYS);
  if (!token) return refuse(env, 503, 'unavailable');
  await env.DB.prepare(
    `INSERT INTO invites (id, kind, parent_id, season_id, team_id, expires_at, max_uses, registration_closes_at)
     VALUES (?, 'player', ?, ?, ?, ?, ?, ?)`,
  )
    .bind(
      inv,
      gate.invite.id,
      gate.claims.season,
      gate.claims.team,
      gate.invite.expires_at,
      parsed.data.maxUses,
      gate.invite.registration_closes_at,
    )
    .run();
  const payload = {
    kind: 'PlayerInvite',
    seasonId: gate.claims.season,
    teamId: gate.claims.team,
    inviteId: inv,
    expiresAt: gate.invite.expires_at,
    maxUses: parsed.data.maxUses,
  };
  await enqueue(env, deps, gate, 'PlayerInvite', payload, 'Link de jogadores');
  return json(201, { token, expiresAt: gate.invite.expires_at }, cors(env));
}

interface ReceiptRow {
  id: string;
  kind: string;
  label: string;
  status: string;
  reason: string | null;
  created_at: number;
}

/** Captain and competitor see everything of their scope; a players link sees only what was sent through it. */
async function status(env: Env, gate: Gate): Promise<Response> {
  const rows =
    gate.claims.kind === 'player'
      ? await env.DB.prepare('SELECT * FROM receipts WHERE invite_id = ? ORDER BY created_at DESC LIMIT ?')
          .bind(gate.claims.inv, LIMITS.statusPage)
          .all<ReceiptRow>()
      : await env.DB.prepare(
          'SELECT * FROM receipts WHERE season_id = ? AND team_id = ? ORDER BY created_at DESC LIMIT ?',
        )
          .bind(gate.claims.season, gate.claims.team, LIMITS.statusPage)
          .all<ReceiptRow>();
  await gate.log('read');
  return json(
    200,
    {
      receipts: rows.results.map((r) => ({
        id: r.id,
        kind: r.kind,
        label: r.label,
        status: r.status,
        reason: r.reason,
        createdAt: r.created_at,
      })),
      registrationClosesAt: gate.invite.registration_closes_at,
    },
    cors(env),
  );
}

type Parsed =
  | {
      ok: true;
      turnstileToken: string | null;
      submission: Submission;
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

/** Multipart with exactly `turnstileToken`, `payload` (JSON) and `file` (PNG, JPEG or WebP by its bytes). */
async function readUpload(request: Request): Promise<Parsed> {
  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return { ok: false, turnstileToken: null };
  }
  const token = form.get('turnstileToken');
  const turnstileToken = typeof token === 'string' && token.length > 0 && token.length <= 2048 ? token : null;
  const known = new Set(['turnstileToken', 'payload', 'file']);
  if ([...form.keys()].some((k) => !known.has(k)) || form.getAll('file').length !== 1)
    return { ok: false, turnstileToken };
  const rawPayload = form.get('payload');
  const file = form.get('file');
  if (typeof rawPayload !== 'string' || rawPayload.length > 16 * 1024 || typeof file === 'string' || !file)
    return { ok: false, turnstileToken };
  let payloadJson: unknown;
  try {
    payloadJson = JSON.parse(rawPayload);
  } catch {
    return { ok: false, turnstileToken };
  }
  const payload = uploadPayloadSchema.safeParse(payloadJson);
  if (!payload.success) return { ok: false, turnstileToken };
  if (file.size === 0 || file.size > MAX_IMAGE_BYTES) return { ok: false, turnstileToken };
  const bytes = await file.arrayBuffer();
  const type = sniffImage(new Uint8Array(bytes));
  if (!type) return { ok: false, turnstileToken };
  return { ok: true, turnstileToken, submission: payload.data, image: { bytes, type } };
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
  registrationClosesAt: z.number().int().positive().nullable().optional(),
});

const invitesBodySchema = z.strictObject({ invites: z.array(remoteInviteSchema).min(1).max(200) });
const ackBodySchema = z.strictObject({ ids: z.array(z.uuid()).min(1).max(LIMITS.queuePage) });
const receiptsBodySchema = z.strictObject({
  items: z
    .array(
      z.strictObject({
        id: z.uuid(),
        status: receiptStatusSchema,
        reason: z.string().max(300).nullable(),
      }),
    )
    .min(1)
    .max(200),
});

interface SubmissionRow {
  id: string;
  invite_id: string;
  kind: string;
  payload: string;
  image_key: string | null;
  created_at: number;
}

/** Pull channel of the local admin. Wrong or missing token looks like a missing route (404). */
async function admin(request: Request, url: URL, env: Env, deps: Deps): Promise<Response> {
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
          `INSERT INTO invites (id, kind, season_id, team_id, expires_at, max_uses, revoked_at, registration_closes_at)
           VALUES (?, ?, ?, ?, ?, ?, ?, ?)
           ON CONFLICT (id) DO UPDATE SET expires_at = excluded.expires_at, max_uses = excluded.max_uses,
             revoked_at = excluded.revoked_at, registration_closes_at = excluded.registration_closes_at`,
        ).bind(
          i.id,
          i.kind,
          i.seasonId,
          i.teamId,
          i.expiresAt,
          i.maxUses,
          i.revokedAt,
          i.registrationClosesAt ?? null,
        ),
      ),
    );
    return json(200, { registered: body.data.invites.length });
  }

  if (request.method === 'PUT' && path === '/v1/admin/receipts') {
    const body = receiptsBodySchema.safeParse(await request.json().catch(() => null));
    if (!body.success) return json(400, { error: 'invalid' });
    await env.DB.batch(
      body.data.items.map((r) =>
        env.DB.prepare('UPDATE receipts SET status = ?, reason = ?, updated_at = ? WHERE id = ?').bind(
          r.status,
          r.reason,
          deps.now(),
          r.id,
        ),
      ),
    );
    return json(200, { updated: body.data.items.length });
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

/** Daily retention job: 30 days for submissions never pulled, 90 days for the usage log and receipts. */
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
  await env.DB.prepare('DELETE FROM receipts WHERE updated_at < ?')
    .bind(now - LIMITS.receiptRetentionMs)
    .run();
}
