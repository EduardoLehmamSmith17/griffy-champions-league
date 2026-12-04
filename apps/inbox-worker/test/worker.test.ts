import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { base64Decode, verifyInvite } from '../src/crypto';
import { cleanup } from '../src/handler';
import {
  NOW,
  OTHER_TEAM,
  PNG,
  SEASON,
  TEAM,
  count,
  crest,
  inviteId,
  register,
  registration,
  setup,
  sign,
  submit,
} from './harness';

/** ADR-007 mandatory security tests of the public write door. */
describe('inbox worker', () => {
  it('accepts a valid scoped submission into the isolated queue and logs the use', async () => {
    const h = setup();
    const token = await register(h, 1);
    const response = await submit(h, token, registration());
    expect(response.status).toBe(202);
    expect(response.headers.get('Access-Control-Allow-Origin')).toBe('https://griffy.example.pages.dev');
    expect(response.headers.get('Cache-Control')).toBe('no-store');
    expect(count(h, 'submissions')).toBe(1);
    const log = h.db.raw.prepare('SELECT result, client FROM invite_uses').all() as {
      result: string;
      client: string;
    }[];
    expect(log).toEqual([{ result: 'accepted', client: expect.stringMatching(/^[0-9a-f]{16}$/) as unknown }]);
    expect(JSON.stringify(log)).not.toContain('203.0.113.7'); // the IP is never stored
  });

  it('decodes padded keys and refuses long padding runs in linear time', () => {
    expect(base64Decode('AAAA')).toEqual(new Uint8Array(3));
    expect(base64Decode('AA==')).toEqual(new Uint8Array(1));
    const start = performance.now();
    expect(base64Decode('A' + '='.repeat(100_000))).toBeNull();
    expect(performance.now() - start).toBeLessThan(100);
  });

  it('verifies the cross-language invite vector signed by the local API', async () => {
    const vector = JSON.parse(
      readFileSync(
        new URL('../../../packages/contracts/fixtures/invite-vector.example.json', import.meta.url),
        'utf8',
      ),
    ) as { material: string; signed: string; claims: { inv: string } };
    const keys = JSON.stringify({ t1: Buffer.from(vector.material).toString('base64') });
    expect((await verifyInvite(vector.signed, keys, NOW))?.inv).toBe(vector.claims.inv);
  });

  it('refuses tampered invites (claims or signature changed, unknown key, wrong secret)', async () => {
    const h = setup();
    const token = await register(h, 1);
    const [version, claims, mac] = token.split('.') as [string, string, string];
    const forged = JSON.parse(Buffer.from(claims, 'base64url').toString()) as Record<string, unknown>;
    forged.team = OTHER_TEAM;
    const tampered = [
      `${version}.${Buffer.from(JSON.stringify(forged)).toString('base64url')}.${mac}`,
      `${version}.${claims}.${mac.slice(0, -2)}AA`,
      sign({ ...forged, team: TEAM, kid: 'zz' }),
      sign(
        { kid: 'k1', inv: inviteId(1), kind: 'captain', season: SEASON, team: TEAM, exp: NOW / 1000 + 3600 },
        'attacker-guessed-secret-000000000',
      ),
      'v1..',
      'not-a-token',
    ];
    for (const bad of tampered) expect((await submit(h, bad, registration())).status).toBe(401);
    expect(count(h, 'submissions')).toBe(0);
  });

  it('refuses expired invites (signed expiry and registered expiry)', async () => {
    const h = setup();
    await register(h, 1);
    const expired = sign({
      kid: 'k1',
      inv: inviteId(1),
      kind: 'captain',
      season: SEASON,
      team: TEAM,
      exp: NOW / 1000 - 1,
    });
    expect((await submit(h, expired, registration())).status).toBe(401);

    const token = await register(h, 2, { expiresAt: NOW + 1000 });
    h.deps.advance(1000);
    expect((await submit(h, token, registration())).status).toBe(401);
    expect(count(h, 'submissions')).toBe(0);
  });

  it('refuses revoked, unregistered and used-up invites, effective immediately', async () => {
    const h = setup();
    const token = await register(h, 1, { maxUses: 1 });
    expect((await submit(h, token, registration())).status).toBe(202);
    expect((await submit(h, token, registration({ displayName: 'Outro Jogador' }))).status).toBe(401); // used up

    const revoked = await register(h, 2);
    await register(h, 2, { revokedAt: NOW });
    expect((await submit(h, revoked, registration())).status).toBe(401);

    const unregistered = sign({
      kid: 'k1',
      inv: inviteId(9),
      kind: 'captain',
      season: SEASON,
      team: TEAM,
      exp: NOW / 1000 + 3600,
    });
    expect((await submit(h, unregistered, registration())).status).toBe(401);
    expect(count(h, 'submissions')).toBe(1);
  });

  it('refuses submissions out of the invite scope', async () => {
    const h = setup();
    const token = await register(h, 1, { kind: 'player' });
    expect((await submit(h, token, registration({ teamId: OTHER_TEAM }))).status).toBe(401);
    expect((await submit(h, token, registration({ seasonId: OTHER_TEAM }))).status).toBe(401);
    expect((await crest(h, token, PNG, 'escudo.png', 'image/png')).status).toBe(401); // player invites cannot send crests
    const captain = await register(h, 2);
    expect(
      (await crest(h, captain, PNG, 'escudo.png', 'image/png', { seasonId: SEASON, teamId: OTHER_TEAM }))
        .status,
    ).toBe(401);
    expect(count(h, 'submissions')).toBe(0);
    const results = h.db.raw.prepare('SELECT result FROM invite_uses').all() as { result: string }[];
    expect(results.every((r) => r.result === 'out_of_scope')).toBe(true);
  });

  it('refuses submissions without a valid Turnstile response', async () => {
    const h = setup();
    const token = await register(h, 1);
    expect((await submit(h, token, registration(), null)).status).toBe(403);
    expect((await submit(h, token, registration(), 'bot')).status).toBe(403);
    h.deps.turnstile = { success: true, hostname: 'evil.example', action: 'submit' };
    expect((await submit(h, token, registration())).status).toBe(403); // token issued for another site
    expect(count(h, 'submissions')).toBe(0);
  });

  it('accepts Cloudflare test keys only in the local mode (http loopback site)', async () => {
    const testSecret = '1x0000000000000000000000000000000AA';
    const dummy = { success: true, hostname: 'example.com' }; // test secrets report no action
    const local = setup({
      env: {
        TURNSTILE_SECRET: testSecret,
        ALLOWED_ORIGIN: 'http://localhost:5174',
        TURNSTILE_HOSTNAME: 'example.com',
      },
    });
    local.deps.turnstile = dummy;
    const localToken = await register(local, 1);
    expect((await submit(local, localToken, registration())).status).toBe(202);

    const deployed = setup({ env: { TURNSTILE_SECRET: testSecret, TURNSTILE_HOSTNAME: 'example.com' } });
    deployed.deps.turnstile = dummy;
    const deployedToken = await register(deployed, 1);
    expect((await submit(deployed, deployedToken, registration())).status).toBe(403); // test secret on a real site
    expect(count(deployed, 'submissions')).toBe(0);

    const real = setup();
    real.deps.turnstile = { success: true, hostname: 'griffy.example.pages.dev' };
    const realToken = await register(real, 1);
    expect((await submit(real, realToken, registration())).status).toBe(403); // real secret still needs the action
  });

  it('limits requests per IP and per invite', async () => {
    const h = setup({ ipLimit: 3 });
    const token = await register(h, 1);
    const statuses = [];
    for (let i = 0; i < 4; i++)
      statuses.push((await submit(h, token, registration({ displayName: `Jogador ${String(i)}` }))).status);
    expect(statuses).toEqual([202, 202, 202, 429]);
    expect((await submit(h, token, registration(), 'human', '198.51.100.9')).status).toBe(202); // another IP

    const busy = setup({ ipLimit: 1000 });
    const busyToken = await register(busy, 1, { maxUses: 100 });
    for (let i = 0; i < 30; i++)
      await submit(
        busy,
        busyToken,
        registration({ displayName: `Jogador ${String(i)}` }),
        'human',
        `198.51.100.${String(i)}`,
      );
    expect((await submit(busy, busyToken, registration(), 'human', '192.0.2.1')).status).toBe(429);
    busy.deps.advance(60 * 60 * 1000 + 1);
    expect((await submit(busy, busyToken, registration(), 'human', '192.0.2.1')).status).toBe(202);
  });

  it('refuses XSS and SQL payloads and keeps the queue intact', async () => {
    const h = setup({ ipLimit: 1000 });
    const token = await register(h, 1);
    const payloads = [
      '<script>alert(1)</script>',
      '<img src=x onerror=alert(1)>',
      "Robert'); DROP TABLE submissions;--",
      '" OR 1=1 --',
      'javascript:alert(1)',
      'Nome\u0000Oculto',
    ];
    for (const value of payloads) {
      expect((await submit(h, token, registration({ displayName: value }))).status).toBe(400);
      expect((await submit(h, token, registration({ gamertag: value }))).status).toBe(400);
    }
    expect((await submit(h, token, registration({ extra: 'campo desconhecido' }))).status).toBe(400);
    // Apostrophes are valid in names: stored as inert data through bound parameters.
    expect((await submit(h, token, registration({ displayName: "D'Ávila O'Neil" }))).status).toBe(202);
    expect(count(h, 'submissions')).toBe(1);
    expect(count(h, 'invites')).toBe(1);
  });

  it('accepts real images into the private quarantine and refuses disguised files and SVG', async () => {
    const h = setup();
    const token = await register(h, 1);
    const svg = new TextEncoder().encode('<svg xmlns="http://www.w3.org/2000/svg" onload="alert(1)"/>');
    const html = new TextEncoder().encode('<html><script>alert(1)</script></html>');
    expect((await crest(h, token, svg, 'escudo.svg', 'image/svg+xml')).status).toBe(400);
    expect((await crest(h, token, svg, 'escudo.png', 'image/png')).status).toBe(400); // disguised by name and type
    expect((await crest(h, token, html, 'escudo.jpg', 'image/jpeg')).status).toBe(400);
    expect(h.r2.objects.size).toBe(0);

    const ok = await crest(h, token, PNG, 'escudo.png', 'image/png');
    expect(ok.status).toBe(202);
    const { id } = (await ok.json()) as { id: string };
    expect([...h.r2.objects.keys()]).toEqual([`quarantine/${id}`]);
  });

  it('refuses other origins, unknown routes and oversized bodies', async () => {
    const h = setup();
    const token = await register(h, 1);
    const foreign = await h.call('/v1/submissions', {
      method: 'POST',
      headers: { Origin: 'https://evil.example', Authorization: `Invite ${token}` },
      body: '{}',
    });
    expect(foreign.status).toBe(403);
    expect((await h.call('/v1/anything', { method: 'GET' })).status).toBe(404);
    const huge = JSON.stringify({
      turnstileToken: 'human',
      submission: registration({ termsVersion: 'x'.repeat(40_000) }),
    });
    expect(
      (
        await h.call('/v1/submissions', {
          method: 'POST',
          headers: { Authorization: `Invite ${token}` },
          body: huge,
        })
      ).status,
    ).toBe(413);
  });

  it('admin channel: wrong token looks like a missing route; pull, image and ack empty the queue', async () => {
    const h = setup();
    const token = await register(h, 1);
    await submit(h, token, registration());
    const posted = await crest(h, token, PNG, 'escudo.png', 'image/png');
    const { id: crestId } = (await posted.json()) as { id: string };

    for (const auth of ['', 'Bearer wrong', `Bearer ${'p'.repeat(47)}`]) {
      const response = await h.adminCall('/v1/admin/queue', { headers: { Authorization: auth } });
      expect(response.status).toBe(404);
    }

    const queue = (await (await h.adminCall('/v1/admin/queue')).json()) as {
      items: { id: string; kind: string; payload: string; hasImage: boolean }[];
    };
    expect(queue.items.map((i) => i.kind)).toEqual(['PlayerRegistration', 'TeamCrest']);
    expect(JSON.parse(queue.items[0]?.payload ?? '{}')).toMatchObject({ displayName: 'Lucas Silva' });
    const image = await h.adminCall(`/v1/admin/images/${crestId}`);
    expect(new Uint8Array(await image.arrayBuffer())).toEqual(PNG);

    const ack = await h.adminCall('/v1/admin/ack', {
      method: 'POST',
      body: JSON.stringify({ ids: queue.items.map((i) => i.id) }),
    });
    expect(ack.status).toBe(200);
    expect(count(h, 'submissions')).toBe(0);
    expect(h.r2.objects.size).toBe(0);
  });

  it('retention removes unpulled submissions after 30 days and the log after 90 days', async () => {
    const h = setup();
    const token = await register(h, 1);
    await crest(h, token, PNG, 'escudo.png', 'image/png');
    await cleanup(h.env, NOW + 29 * 24 * 3600 * 1000);
    expect(count(h, 'submissions')).toBe(1);
    await cleanup(h.env, NOW + 31 * 24 * 3600 * 1000);
    expect(count(h, 'submissions')).toBe(0);
    expect(h.r2.objects.size).toBe(0);
    expect(count(h, 'invite_uses')).toBe(1);
    await cleanup(h.env, NOW + 91 * 24 * 3600 * 1000);
    expect(count(h, 'invite_uses')).toBe(0);
  });
});
