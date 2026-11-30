import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseRegulations } from '../src';

const fixture = JSON.parse(
  readFileSync(new URL('../fixtures/regulations.example.json', import.meta.url), 'utf8'),
) as Record<string, unknown>;

describe('public regulations contract', () => {
  it('accepts the shared fixture with the public version history', () => {
    const data = parseRegulations(fixture);
    expect(data.regulations[0]?.history[1]?.publicReason).toBe('Correção de digitação.');
  });

  it('rejects unknown fields', () => {
    expect(() => parseRegulations({ ...fixture, draft: 'x' })).toThrow();
  });
});
