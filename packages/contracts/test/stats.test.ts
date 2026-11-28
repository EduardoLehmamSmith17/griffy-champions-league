import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { formatStatMatch, highlightCards, parseDashboard, parseStats } from '../src';

const read = (name: string) =>
  JSON.parse(readFileSync(new URL(`../fixtures/${name}`, import.meta.url), 'utf8')) as Record<
    string,
    unknown
  >;

describe('public stats contract', () => {
  it('accepts the shared fixture', () => {
    const stats = parseStats(read('stats.example.json'));
    const player = stats.seasons[0]?.players[0];
    expect(player?.pointsPercentage).toBe(100);
    expect(player?.biggestWin && formatStatMatch(player.biggestWin)).toBe('2 x 1');
  });

  it('rejects unknown fields (nothing private sneaks in)', () => {
    const fixture = read('stats.example.json');
    expect(() => parseStats({ ...fixture, adminNotes: 'x' })).toThrow();
  });

  it('highlight cards point to existing highlight fields', () => {
    const highlights = parseStats(read('stats.example.json')).seasons[0]?.highlights;
    for (const card of highlightCards) expect(highlights).toHaveProperty(card.key);
  });
});

describe('public dashboard contract', () => {
  it('accepts the shared fixture', () => {
    expect(parseDashboard(read('dashboard.example.json')).announcements[0]?.title).toBe('Rodada 2 liberada');
  });

  it('accepts no current season (empty state)', () => {
    expect(
      parseDashboard({ ...read('dashboard.example.json'), currentSeason: null }).currentSeason,
    ).toBeNull();
  });
});
