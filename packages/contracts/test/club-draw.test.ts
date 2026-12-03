import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { commitmentOf, inputNames, inputsHash, runClubDraw, verifyDraw, type DrawResult } from '../src';

interface Vector {
  name: string;
  inputsCanonical: string;
  inputsHash: string;
  seed: string;
  commitment: string;
  expected: DrawResult;
}

const dir = new URL('../test-vectors/clubs/', import.meta.url);
const vectors: Vector[] = readdirSync(dir)
  .filter((f) => f.endsWith('.json'))
  .map((f) => JSON.parse(readFileSync(new URL(f, dir), 'utf8')) as Vector);

describe('club draw verifier (griffy-clubs/1) reproduces the C# implementation', () => {
  it('has vectors to check', () => expect(vectors.length).toBeGreaterThanOrEqual(2));

  it.each(vectors.map((v) => [v.name, v] as const))(
    '%s: hashes, commitment and result match',
    async (_, v) => {
      expect(await inputsHash(v.inputsCanonical)).toBe(v.inputsHash);
      expect(await commitmentOf(v.seed)).toBe(v.commitment);
      expect(await runClubDraw(v.inputsCanonical, v.seed)).toEqual(v.expected);
    },
  );

  it('verifyDraw dispatches by algorithm and detects a tampered result', async () => {
    const v = vectors.find((x) => x.name === 'two-bands') as Vector;
    expect((await verifyDraw({ ...v, result: v.expected })).resultMatches).toBe(true);

    const swapped = structuredClone(v.expected);
    const [first, second] = swapped.clubs;
    if (!first || !second) throw new Error('vector needs two clubs');
    [first.clubId, second.clubId] = [second.clubId, first.clubId];
    expect((await verifyDraw({ ...v, result: swapped })).resultMatches).toBe(false);
  });

  it('names players and clubs from the published inputs', () => {
    const v = vectors.find((x) => x.name === 'one-band') as Vector;
    const names = [...inputNames(v.inputsCanonical).values()];
    expect(names).toContain('Finalista 1');
    expect(names).toContain('Clube 1');
  });
});
