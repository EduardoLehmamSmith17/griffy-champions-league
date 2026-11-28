import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { commitmentOf, groupName, inputsHash, runDraw, verifyDraw, type DrawResult } from '../src';

interface Vector {
  name: string;
  inputsCanonical: string;
  inputsHash: string;
  seed: string;
  commitment: string;
  expected: DrawResult;
}

const dir = new URL('../test-vectors/draw/', import.meta.url);
const vectors: Vector[] = readdirSync(dir)
  .filter((f) => f.endsWith('.json'))
  .map((f) => JSON.parse(readFileSync(new URL(f, dir), 'utf8')) as Vector);

describe('draw verifier (griffy-draw/1) reproduces the C# implementation', () => {
  it('has vectors to check', () => expect(vectors.length).toBeGreaterThanOrEqual(3));

  it.each(vectors.map((v) => [v.name, v] as const))(
    '%s: hashes, commitment and result match',
    async (_, v) => {
      expect(await inputsHash(v.inputsCanonical)).toBe(v.inputsHash);
      expect(await commitmentOf(v.seed)).toBe(v.commitment);
      expect(await runDraw(v.inputsCanonical, v.seed)).toEqual(v.expected);
    },
  );

  it('verifyDraw accepts a genuine draw', async () => {
    const v = vectors[0] as Vector;
    const check = await verifyDraw({ ...v, result: v.expected });
    expect(check).toMatchObject({ inputsHashMatches: true, commitmentMatches: true, resultMatches: true });
  });

  it('verifyDraw detects a tampered result, seed or inputs', async () => {
    const v = vectors.find((x) => x.name === 'two-pools-groups-and-clubs') as Vector;
    const swapped = structuredClone(v.expected);
    const first = swapped.groups[0];
    const second = swapped.groups[1];
    if (!first || !second) throw new Error('vector needs two groups');
    [first.participantIds[0], second.participantIds[0]] = [
      second.participantIds[0] as string,
      first.participantIds[0] as string,
    ];
    expect((await verifyDraw({ ...v, result: swapped })).resultMatches).toBe(false);

    const otherSeed = '11' + v.seed.slice(2);
    expect((await verifyDraw({ ...v, seed: otherSeed, result: v.expected })).commitmentMatches).toBe(false);

    const otherInputs = v.inputsCanonical.replace('Jogador 1', 'Jogador X');
    expect(
      (await verifyDraw({ ...v, inputsCanonical: otherInputs, result: v.expected })).inputsHashMatches,
    ).toBe(false);
  });

  it('names groups like the C# side', () => {
    expect([groupName(0), groupName(25), groupName(26), groupName(27)]).toEqual(['A', 'Z', 'AA', 'AB']);
  });
});
