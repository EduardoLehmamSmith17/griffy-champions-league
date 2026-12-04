import {
  seasonModality,
  type Modality,
  type PublicCategoryStats,
  type PublicEvent,
  type PublicMatch,
  type PublicPlayerStats,
  type PublicRating,
  type PublicSeason,
  type PublicStats,
} from '@griffy/contracts';

/**
 * MVP 3 E6 (D26): consolidated rankings. Every number comes from stats.json (calculated by the API); this file only
 * picks the block of the chosen level, orders it by the chosen metric and finds the matches behind each number.
 * Categories (modalities) never mix.
 */
export type Level = 'career' | 'version' | 'event' | 'competition';

export type Metric =
  | 'griffyRating'
  | 'pointsPercentage'
  | 'goalDifferencePerMatch'
  | 'goalsForPerMatch'
  | 'goalsAgainstPerMatch'
  | 'points'
  | 'wins'
  | 'goalsFor';

export const levelLabels: Record<Level, string> = {
  career: 'Carreira',
  version: 'Temporada (versão do jogo)',
  event: 'Evento',
  competition: 'Competição',
};

export const metricLabels: Record<Metric, string> = {
  griffyRating: 'Griffy Rating',
  pointsPercentage: 'Aproveitamento',
  goalDifferencePerMatch: 'Saldo de gols por jogo',
  goalsForPerMatch: 'Gols marcados por jogo',
  goalsAgainstPerMatch: 'Gols sofridos por jogo',
  points: 'Pontos',
  wins: 'Vitórias',
  goalsFor: 'Gols marcados',
};

/** Normalized metrics compare people with different numbers of matches, so they need the minimum of matches. */
export const isNormalized = (metric: Metric) =>
  metric === 'griffyRating' ||
  metric === 'pointsPercentage' ||
  metric === 'goalDifferencePerMatch' ||
  metric === 'goalsForPerMatch' ||
  metric === 'goalsAgainstPerMatch';

export interface RankingRow {
  participantId: string;
  position: number;
  value: number;
  played: number;
}

export interface Scope {
  level: Level;
  /** Game version name, event id or season id (ignored for the career). */
  key: string | null;
}

/** Seasons of a category behind a level: official championships only, except a competition, which is itself. */
export function scopeSeasons(
  seasons: readonly PublicSeason[],
  events: readonly PublicEvent[],
  modality: Modality,
  scope: Scope,
): PublicSeason[] {
  const ofCategory = seasons.filter((s) => seasonModality(s) === modality);
  if (scope.level === 'competition') return ofCategory.filter((s) => s.id === scope.key);
  const official = ofCategory.filter((s) => s.category !== 'Friendly');
  if (scope.level === 'version') return official.filter((s) => s.gameVersion === scope.key);
  if (scope.level === 'event') {
    const ids = new Set(events.find((e) => e.id === scope.key)?.competitions.map((c) => c.seasonId) ?? []);
    return official.filter((s) => ids.has(s.id));
  }
  return official;
}

/** The published block of one level of one category (null when nothing was played there yet). */
export function blockOf(
  stats: PublicStats,
  category: PublicCategoryStats,
  scope: Scope,
): readonly PublicPlayerStats[] | null {
  switch (scope.level) {
    case 'career':
      return category.career.players;
    case 'version':
      return category.versions.find((v) => v.gameVersion === scope.key)?.players ?? null;
    case 'event':
      return category.events.find((e) => e.eventId === scope.key)?.players ?? null;
    case 'competition':
      return stats.seasons.find((s) => s.seasonId === scope.key)?.players ?? null;
  }
}

function valueOf(p: PublicPlayerStats, metric: Exclude<Metric, 'griffyRating'>): number {
  const perMatch = (n: number) => (p.played === 0 ? 0 : Math.round((n / p.played) * 100) / 100);
  switch (metric) {
    case 'pointsPercentage':
      return p.pointsPercentage;
    case 'goalDifferencePerMatch':
      return perMatch(p.goalDifference);
    case 'goalsForPerMatch':
      return perMatch(p.goalsFor);
    case 'goalsAgainstPerMatch':
      return perMatch(p.goalsAgainst);
    case 'points':
      return p.points;
    case 'wins':
      return p.wins;
    case 'goalsFor':
      return p.goalsFor;
  }
}

/** Shared positions on equal values (1, 2, 2, 4); fewer conceded is better. */
function rank(rows: Omit<RankingRow, 'position'>[], ascending: boolean): RankingRow[] {
  const sorted = [...rows].sort(
    (a, b) => (ascending ? a.value - b.value : b.value - a.value) || b.played - a.played,
  );
  return sorted.map((row, i) => {
    const first = sorted.findIndex((x) => x.value === row.value);
    return { ...row, position: (first === -1 ? i : first) + 1 };
  });
}

export function rankPlayers(
  players: readonly PublicPlayerStats[],
  metric: Exclude<Metric, 'griffyRating'>,
  minimum: number,
): RankingRow[] {
  const eligible = isNormalized(metric) ? players.filter((p) => p.played >= Math.max(1, minimum)) : players;
  return rank(
    eligible.map((p) => ({ participantId: p.participantId, value: valueOf(p, metric), played: p.played })),
    metric === 'goalsAgainstPerMatch',
  );
}

export function rankRatings(ratings: readonly PublicRating[], minimum: number): RankingRow[] {
  return rank(
    ratings
      .filter((r) => r.played >= Math.max(1, minimum))
      .map((r) => ({ participantId: r.participantId, value: r.rating, played: r.played })),
    false,
  );
}

export function formatValue(metric: Metric, value: number): string {
  if (metric === 'pointsPercentage') return `${value.toLocaleString('pt-BR')}%`;
  if (metric === 'griffyRating' || metric === 'points' || metric === 'wins' || metric === 'goalsFor') {
    return String(value);
  }
  return value.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

const playedAt = (m: PublicMatch) => m.history[0]?.recordedAt ?? m.scheduledAt ?? '';

/** Official matches (never scheduled or voided) of one competitor inside the seasons of a level, newest first. */
export function matchesBehind(
  matches: readonly PublicMatch[],
  seasonIds: ReadonlySet<string>,
  participantId: string,
): PublicMatch[] {
  return matches
    .filter(
      (m) =>
        seasonIds.has(m.seasonId) &&
        m.state !== 'Scheduled' &&
        m.state !== 'Voided' &&
        (m.homeId === participantId || m.awayId === participantId),
    )
    .sort((a, b) => playedAt(b).localeCompare(playedAt(a)));
}
