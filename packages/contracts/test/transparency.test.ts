import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseTransparency, verifyDraw } from '../src';

const fixture = JSON.parse(
  readFileSync(new URL('../fixtures/transparency.example.json', import.meta.url), 'utf8'),
) as unknown;

describe('public transparency contract', () => {
  it('accepts the shared fixture and its confirmed draw verifies', async () => {
    const data = parseTransparency(fixture);
    const confirmed = data.draws.find((d) => d.status === 'Confirmed');
    if (!confirmed?.seed || !confirmed.result) throw new Error('fixture needs a confirmed draw');
    const check = await verifyDraw({ ...confirmed, seed: confirmed.seed, result: confirmed.result });
    expect(check).toMatchObject({ inputsHashMatches: true, commitmentMatches: true, resultMatches: true });
  });

  it('rejects test draws or unknown fields', () => {
    const data = parseTransparency(fixture);
    expect(() => parseTransparency({ ...data, draws: [{ ...data.draws[0], isTest: true }] })).toThrow();
  });
});
