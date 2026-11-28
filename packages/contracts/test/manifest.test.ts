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

  it('rejects an unsupported schema version', () => {
    expect(() => parseManifest({ ...(fixture as object), schemaVersion: 2 })).toThrow();
  });
});
