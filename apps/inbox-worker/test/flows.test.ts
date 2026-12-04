import { describe, expect, it } from 'vitest';
import { verifyInvite } from '../src/crypto';
import {
  NOW,
  PNG,
  SEASON,
  TEAM,
  count,
  inviteId,
  register,
  registration,
  setup,
  submit,
  upload,
  type Harness,
} from './harness';

const MATCH = '0193a000-0000-7000-8000-0000000000a1';

const status = (h: Harness, token: string) =>
  h.call('/v1/status', { method: 'GET', headers: { Authorization: `Invite ${token}` } });

const playersLink = (h: Harness, token: string, body: unknown = { turnstileToken: 'human', maxUses: 20 }) =>
  h.call('/v1/player-invites', {
    method: 'POST',
    headers: { Authorization: `Invite ${token}`, 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });

function resultForm(extra: Record<string, unknown> = {}, file: Uint8Array<ArrayBuffer> = PNG) {
  const form = new FormData();
  form.append('turnstileToken', 'human');
  form.append(
    'payload',
    JSON.stringify({
      kind: 'MatchResult',
      seasonId: SEASON,
      teamId: TEAM,
      matchId: MATCH,
      homeGoals: 2,
      awayGoals: 1,
      shootoutWinnerId: null,
      sheet: null,
      ...extra,
    }),
  );
  form.append('file', new File([file], 'placar.png', { type: 'image/png' }));
  return form;
}

/** M7 and M8 flows on top of the ADR-007 door. */
describe('inbox worker flows', () => {
  it('captain creates a players link bound to the captain invite', async () => {
    const h = setup();
    const captain = await register(h, 1);
    const created = await playersLink(h, captain);
    expect(created.status).toBe(201);
    const { token } = (await created.json()) as { token: string };
    const claims = await verifyInvite(token, h.env.INVITE_KEYS, NOW);
    expect(claims).toMatchObject({ kind: 'player', season: SEASON, team: TEAM });

    // The local API learns the new invite on the next pull.
    const queue = (await (await h.adminCall('/v1/admin/queue')).json()) as {
      items: { kind: string; payload: string }[];
    };
    expect(queue.items.map((i) => i.kind)).toEqual(['PlayerInvite']);
    expect(JSON.parse(queue.items[0]?.payload ?? '{}')).toMatchObject({ inviteId: claims?.inv, maxUses: 20 });

    expect((await submit(h, token, registration())).status).toBe(202);
    // A player link can only register: no crest, no second players link.
    expect((await playersLink(h, token)).status).toBe(401);
    expect((await submit(h, token, { ...registration(), kind: 'CheckIn', matchId: MATCH })).status).toBe(400);

    // Revoking the captain invite also stops the players link at once.
    await register(h, 1, { revokedAt: NOW });
    expect((await submit(h, token, registration({ displayName: 'Outro Jogador' }))).status).toBe(401);
  });

  it('players link needs Turnstile and a valid body', async () => {
    const h = setup();
    const captain = await register(h, 1);
    expect((await playersLink(h, captain, { maxUses: 20 })).status).toBe(403);
    expect((await playersLink(h, captain, { turnstileToken: 'human', maxUses: 500 })).status).toBe(400);
    expect(count(h, 'invites')).toBe(1);
  });

  it('refuses player registrations after the registration deadline', async () => {
    const h = setup();
    const token = await register(h, 1, { registrationClosesAt: NOW + 60_000 });
    expect((await submit(h, token, registration())).status).toBe(202);
    h.deps.advance(60_000);
    const late = await submit(h, token, registration({ displayName: 'Atrasado' }));
    expect(late.status).toBe(403);
    expect(await late.json()).toEqual({ error: 'closed' });
  });

  it('sender sees the status of its own submissions only', async () => {
    const h = setup();
    const captain = await register(h, 1);
    const other = await register(h, 2, { teamId: '0193a000-0000-7000-8000-0000000000e2' });
    const sent = (await (await submit(h, captain, registration())).json()) as { id: string };

    const mine = (await (await status(h, captain)).json()) as {
      receipts: { id: string; label: string; status: string }[];
    };
    expect(mine.receipts).toEqual([
      expect.objectContaining({ id: sent.id, label: 'Lucas Silva', status: 'pending' }) as unknown,
    ]);
    const theirs = (await (await status(h, other)).json()) as { receipts: unknown[] };
    expect(theirs.receipts).toEqual([]);

    // The organizer's decision is pushed back and shown with the reason.
    const pushed = await h.adminCall('/v1/admin/receipts', {
      method: 'PUT',
      body: JSON.stringify({ items: [{ id: sent.id, status: 'rejected', reason: 'Nome não confere.' }] }),
    });
    expect(pushed.status).toBe(200);
    const after = (await (await status(h, captain)).json()) as {
      receipts: { status: string; reason: string }[];
    };
    expect(after.receipts[0]).toMatchObject({ status: 'rejected', reason: 'Nome não confere.' });

    expect((await status(h, 'v1.e30.AAAA')).status).toBe(401);
    const forged = await h.call('/v1/admin/receipts', {
      method: 'PUT',
      headers: { Authorization: 'Bearer wrong' },
      body: JSON.stringify({ items: [{ id: sent.id, status: 'approved', reason: null }] }),
    });
    expect(forged.status).toBe(404);
  });

  it('competitor sends check-in and result with a print, never squad data', async () => {
    const h = setup();
    const token = await register(h, 1, { kind: 'competitor' });
    const checkIn = { kind: 'CheckIn', seasonId: SEASON, teamId: TEAM, matchId: MATCH };
    expect((await submit(h, token, checkIn)).status).toBe(202);
    expect((await upload(h, token, resultForm())).status).toBe(202);
    expect((await submit(h, token, registration())).status).toBe(401);
    expect((await playersLink(h, token)).status).toBe(401);

    // Result without a real image, with extra fields or out of scope is refused.
    const svg = new TextEncoder().encode('<svg xmlns="http://www.w3.org/2000/svg"/>');
    expect((await upload(h, token, resultForm({}, svg))).status).toBe(400);
    expect((await upload(h, token, resultForm({ homeGoals: -1 }))).status).toBe(400);
    expect((await upload(h, token, resultForm({ teamId: inviteId(9) }))).status).toBe(401);
    const extra = resultForm();
    extra.append('note', '<script>');
    expect((await upload(h, token, extra)).status).toBe(400);
    expect(count(h, 'submissions')).toBe(2);
  });
});
