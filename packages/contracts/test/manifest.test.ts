import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseManifest } from '../src';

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

  it('rejects an unsupported schema version', () => {
    expect(() => parseManifest({ ...(fixture as object), schemaVersion: 2 })).toThrow();
  });
});
