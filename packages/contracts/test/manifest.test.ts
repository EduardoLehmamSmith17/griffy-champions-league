import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { isFeatureOn, parseManifest } from '../src';

const fixture: unknown = JSON.parse(
  readFileSync(new URL('../fixtures/manifest.example.json', import.meta.url), 'utf8'),
);

describe('public manifest contract', () => {
  it('accepts the shared fixture (same file the C# contract test uses)', () => {
    expect(parseManifest(fixture).league.name).toBe('Griffy Champions League');
  });

  it('rejects unknown fields so private data cannot slip into the public JSON', () => {
    expect(() => parseManifest({ ...(fixture as object), adminNotes: 'secret' })).toThrow();
  });

  it('accepts a manifest published before the logo and Instagram existed (deploy before republish)', () => {
    const old = { ...(fixture as object), league: { name: 'Liga', tagline: null } };
    expect(parseManifest(old).league.logoPath).toBeUndefined();
  });

  it('only accepts a hash-named logo under images/brand and a plain Instagram handle', () => {
    const league = (extra: object) => ({
      ...(fixture as object),
      league: { name: 'Liga', tagline: null, logoPath: null, instagram: null, ...extra },
    });
    expect(() => parseManifest(league({ logoPath: 'https://evil.example/x.svg' }))).toThrow();
    expect(() => parseManifest(league({ instagram: 'javascript:alert(1)' }))).toThrow();
    expect(
      parseManifest(league({ logoPath: `images/brand/${'a'.repeat(64)}.webp` })).league.logoPath,
    ).toContain('images/brand/');
  });

  it('accepts a public contact e-mail for data requests and rejects anything else (E8)', () => {
    const fixture = JSON.parse(
      readFileSync(new URL('../fixtures/manifest.example.json', import.meta.url), 'utf8'),
    ) as {
      league: Record<string, unknown>;
    };
    const withEmail = (contactEmail: unknown) => ({
      ...fixture,
      league: { ...fixture.league, contactEmail },
    });
    expect(parseManifest(withEmail('contato@griffy.test')).league.contactEmail).toBe('contato@griffy.test');
    expect(parseManifest(withEmail(null)).league.contactEmail).toBeNull();
    expect(() => parseManifest(withEmail('javascript:alert(1)'))).toThrow();
  });

  it('rejects an unsupported schema version', () => {
    expect(() => parseManifest({ ...(fixture as object), schemaVersion: 2 })).toThrow();
  });
  it('public write is optional and only accepts an https Worker (http on loopback) and a plain site key (ADR-007)', () => {
    const base = fixture as object;
    expect(parseManifest(base).publicWrite).toBeUndefined();
    const ok = { inboxUrl: 'https://inbox.example.workers.dev', turnstileSiteKey: '0x4AAAAAAAexample' };
    expect(parseManifest({ ...base, publicWrite: ok }).publicWrite?.inboxUrl).toBe(ok.inboxUrl);
    expect(() =>
      parseManifest({ ...base, publicWrite: { ...ok, inboxUrl: 'http://inbox.example.com' } }),
    ).toThrow();
    const local = { ...ok, inboxUrl: 'http://127.0.0.1:8787' }; // local test mode only
    expect(parseManifest({ ...base, publicWrite: local }).publicWrite?.inboxUrl).toBe(local.inboxUrl);
    expect(() =>
      parseManifest({ ...base, publicWrite: { ...ok, inboxUrl: 'http://127.0.0.1.evil.example' } }),
    ).toThrow();
    expect(() =>
      parseManifest({ ...base, publicWrite: { ...ok, inboxUrl: 'javascript:alert(1)' } }),
    ).toThrow();
    expect(() =>
      parseManifest({ ...base, publicWrite: { ...ok, turnstileSiteKey: '"><script>' } }),
    ).toThrow();
    expect(() => parseManifest({ ...base, publicWrite: { ...ok, secret: 'x' } })).toThrow();
  });
  it('feature flags are optional booleans; absent or false means off (ADR-010)', () => {
    const base = fixture as object;
    expect(isFeatureOn(parseManifest(base), 'events')).toBe(false);
    expect(isFeatureOn(parseManifest({ ...base, features: { events: true } }), 'events')).toBe(true);
    expect(isFeatureOn(parseManifest({ ...base, features: { events: false, later: true } }), 'events')).toBe(
      false,
    );
    expect(() => parseManifest({ ...base, features: { events: 'yes' } })).toThrow();
    expect(() => parseManifest({ ...base, features: { '<script>': true } })).toThrow();
    expect(isFeatureOn(null, 'events')).toBe(false);
  });
});
