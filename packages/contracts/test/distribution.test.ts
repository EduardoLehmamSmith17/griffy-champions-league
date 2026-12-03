import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import {
  commitmentOf,
  inputNames,
  inputsHash,
  runDistribution,
  snake,
  verifyDraw,
  type DrawResult,
} from '../src';

interface Vector {
  name: string;
  inputsCanonical: string;
  inputsHash: string;
  seed: string;
  commitment: string;
  expected: DrawResult;
}

const dir = new URL('../test-vectors/distribution/', import.meta.url);
const vectors: Vector[] = readdirSync(dir)
  .filter((f) => f.endsWith('.json'))
  .map((f) => JSON.parse(readFileSync(new URL(f, dir), 'utf8')) as Vector);

describe('distribution verifier (griffy-distribution/1) reproduces the C# implementation', () => {
  it('has vectors to check', () => expect(vectors.length).toBeGreaterThanOrEqual(3));

  it.each(vectors.map((v) => [v.name, v] as const))(
    '%s: hashes, commitment and result match',
    async (_, v) => {
      expect(await inputsHash(v.inputsCanonical)).toBe(v.inputsHash);
      expect(await commitmentOf(v.seed)).toBe(v.commitment);
      expect(await runDistribution(v.inputsCanonical, v.seed)).toEqual(v.expected);
    },
  );

  it('verifyDraw dispatches by algorithm and detects a tampered result', async () => {
    const v = vectors.find((x) => x.name === 'random-one-bucket') as Vector;
    expect(await verifyDraw({ ...v, result: v.expected })).toMatchObject({
      inputsHashMatches: true,
      commitmentMatches: true,
      resultMatches: true,
    });

    const swapped = structuredClone(v.expected);
    const [first, second] = swapped.groups;
    if (!first || !second) throw new Error('vector needs two competitions');
    [first.participantIds[0], second.participantIds[0]] = [
      second.participantIds[0] as string,
      first.participantIds[0] as string,
    ];
    expect((await verifyDraw({ ...v, result: swapped })).resultMatches).toBe(false);
  });

  it('snake goes forward and back', () => {
    expect([0, 1, 2, 3, 4, 5, 6].map((k) => snake(k, 3))).toEqual([0, 1, 2, 2, 1, 0, 0]);
  });

  it('names come from the published inputs', () => {
    const v = vectors[0] as Vector;
    expect([...inputNames(v.inputsCanonical).values()]).toContain('Jogador 1');
    expect(inputNames('not json').size).toBe(0);
  });
});
