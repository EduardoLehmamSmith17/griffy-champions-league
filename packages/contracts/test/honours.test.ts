import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseHallOfFame, parseRivalries, rankingInfo, rivalryLabel } from '../src';

const read = (name: string) =>
  JSON.parse(readFileSync(new URL(`../fixtures/${name}`, import.meta.url), 'utf8')) as Record<
    string,
    unknown
  >;

describe('hall of fame contract', () => {
  it('accepts the shared fixture and every ranking has a title', () => {
    const hall = parseHallOfFame(read('hall-of-fame.example.json'));
    expect(hall.rankings[0]?.entries[0]?.composition[0]?.value).toBe('5★');
    for (const r of hall.rankings) expect(rankingInfo[r.key].title).toBeTruthy();
  });

  it('rejects unknown fields', () => {
    expect(() => parseHallOfFame({ ...read('hall-of-fame.example.json'), adminNotes: 'x' })).toThrow();
  });
});

describe('rivalries contract', () => {
  it('accepts the shared fixture and explains the label', () => {
    const data = parseRivalries(read('rivalries.example.json'));
    const r = data.rivalries[0];
    if (!r) throw new Error('fixture needs a rivalry');
    const names: Record<string, string> = { [r.playerA]: 'Ana', [r.playerB]: 'Bia' };
    expect(rivalryLabel(r, (id) => names[id] ?? '?')).toBe('Ana é carrasco de Bia (freguesia)');
    expect(rivalryLabel({ ...r, label: 'Balanced' }, () => '?')).toBe('Rivalidade equilibrada');
    expect(rivalryLabel({ ...r, label: null }, () => '?')).toBeNull();
  });
});
