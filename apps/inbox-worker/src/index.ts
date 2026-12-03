import type { Deps, Env, TurnstileOutcome } from './env';
import { cleanup, handle } from './handler';

/**
 * ADR-007 inbox Worker: the only public write door. Accepts invite-scoped submissions into an isolated D1 queue
 * (images into a private R2 quarantine) and lets the local admin pull them. It never reaches the official database.
 */
const deps: Deps = {
  now: () => Date.now(),
  newId: () => crypto.randomUUID(),
  async verifyTurnstile(token, ip, env) {
    const form = new FormData();
    form.append('secret', env.TURNSTILE_SECRET);
    form.append('response', token);
    form.append('remoteip', ip);
    form.append('idempotency_key', crypto.randomUUID());
    try {
      const response = await fetch('https://challenges.cloudflare.com/turnstile/v0/siteverify', {
        method: 'POST',
        body: form,
      });
      if (!response.ok) return { success: false };
      return (await response.json()) as TurnstileOutcome;
    } catch {
      return { success: false };
    }
  },
};

export default {
  fetch: (request: Request, env: Env) => handle(request, env, deps),
  scheduled: (_controller: unknown, env: Env, ctx: { waitUntil(promise: Promise<unknown>): void }) => {
    ctx.waitUntil(cleanup(env, Date.now()));
  },
};
