import { z } from 'zod';
import { imagePathSchema } from './participants';
import { modalitySchema } from './seasons';
import { playerPositionSchema } from './teams';

/**
 * Public statistics (stats.json) and home panel (dashboard.json). Mirror of
 * Griffy.Application.Publishing.PublicStats / PublicDashboard (C#), checked against
 * fixtures/stats.example.json and fixtures/dashboard.example.json.
 * Every number is calculated by the API (StatsCalculator); sites only display them.
 */
export const STATS_SCHEMA_VERSION = 1;
export const DASHBOARD_SCHEMA_VERSION = 1;

const count = z.number().int().min(0);
const datetime = z.iso.datetime({ offset: true });

export const outcomeSchema = z.enum(['Win', 'Draw', 'Loss']);

export const publicStatMatchSchema = z.strictObject({
  matchId: z.uuid(),
  participantId: z.uuid(),
  opponentId: z.uuid(),
  goalsFor: count,
  goalsAgainst: count,
});

export const publicPlayerStatsSchema = z.strictObject({
  participantId: z.uuid(),
  played: count,
  wins: count,
  draws: count,
  losses: count,
  goalsFor: count,
  goalsAgainst: count,
  goalDifference: z.number().int(),
  points: z.number().int(),
  possiblePoints: count,
  pointsPercentage: z.number().min(0).max(100),
  longestWinStreak: count,
  longestUnbeatenStreak: count,
  longestWinlessStreak: count,
  recentForm: z.array(outcomeSchema).max(5),
  biggestWin: publicStatMatchSchema.nullable(),
  biggestLoss: publicStatMatchSchema.nullable(),
});

const leaderSchema = z.strictObject({
  participantIds: z.array(z.uuid()).min(1),
  value: z.number().int(),
  played: count,
});

export const publicHighlightsSchema = z.strictObject({
  matches: count,
  goals: count,
  averageGoals: z.number().min(0),
  topScorer: leaderSchema.nullable(),
  bestDefence: leaderSchema.nullable(),
  mostWins: leaderSchema.nullable(),
  mostPlayed: leaderSchema.nullable(),
  bestCampaign: leaderSchema.nullable(),
  longestWinStreak: leaderSchema.nullable(),
  longestUnbeatenStreak: leaderSchema.nullable(),
  biggestWin: publicStatMatchSchema.nullable(),
});

const block = {
  players: z.array(publicPlayerStatsSchema),
  highlights: publicHighlightsSchema,
};

/**
 * D17: individual statistics of a Clubs championship (only when the organizer turned them on). Rankings come
 * from the match sheets that add up to the official score.
 */
export const publicIndividualStatsSchema = z.strictObject({
  players: z.array(
    z.strictObject({
      participantId: z.uuid(),
      teamId: z.uuid(),
      matches: count,
      goals: count,
      assists: count,
      manOfTheMatch: count,
    }),
  ),
  /** Least conceded: average per match, at least half of the team's played matches. */
  goalkeepers: z.array(
    z.strictObject({
      participantId: z.uuid(),
      teamId: z.uuid(),
      matches: z.number().int().min(1),
      goalsConceded: count,
      average: z.number().min(0),
    }),
  ),
  /** Team of the championship: suggested by the numbers ("auto") or adjusted by the organizer. */
  allStars: z.strictObject({
    source: z.enum(['auto', 'organizer']),
    players: z.array(z.strictObject({ participantId: z.uuid(), position: playerPositionSchema })).max(11),
  }),
});
export type PublicIndividualStats = z.infer<typeof publicIndividualStatsSchema>;

export const publicClubsCareerSchema = z.strictObject({
  participantId: z.uuid(),
  championships: z.number().int().min(1),
  matches: count,
  goals: count,
  assists: count,
  manOfTheMatch: count,
});
export type PublicClubsCareer = z.infer<typeof publicClubsCareerSchema>;

/** E6 (DP-49): one rating change; values rounded to whole points (the full value is recalculable). */
export const publicRatingChangeSchema = z.strictObject({
  matchId: z.uuid(),
  opponentId: z.uuid(),
  before: z.number().int(),
  after: z.number().int(),
});

/** E6: Griffy Rating of one competitor in one category, with every match that moved it (traceability). */
export const publicRatingSchema = z.strictObject({
  participantId: z.uuid(),
  rating: z.number().int(),
  played: count,
  wins: count,
  draws: count,
  losses: count,
  history: z.array(publicRatingChangeSchema),
});
export type PublicRating = z.infer<typeof publicRatingSchema>;

/**
 * E6 (D26): consolidated numbers of one category (modality), never mixed with the others: career, per game
 * version and per event (official championships, no friendlies), plus the Griffy Rating (friendlies and walkovers
 * count, DP-50). In Pro Clubs the competitor is the team (DP-51).
 */
export const publicCategoryStatsSchema = z.strictObject({
  modality: modalitySchema,
  career: z.strictObject(block),
  versions: z.array(z.strictObject({ gameVersion: z.string().min(1).max(80), ...block })),
  events: z.array(z.strictObject({ eventId: z.uuid(), ...block })),
  ratings: z.array(publicRatingSchema),
});
export type PublicCategoryStats = z.infer<typeof publicCategoryStatsSchema>;

export const publicStatsSchema = z.strictObject({
  schemaVersion: z.literal(STATS_SCHEMA_VERSION),
  generatedAt: datetime,
  seasons: z.array(
    z.strictObject({ seasonId: z.uuid(), ...block, individual: publicIndividualStatsSchema.optional() }),
  ),
  career: z.strictObject(block),
  versions: z.array(z.strictObject({ gameVersion: z.string().min(1).max(80), ...block })),
  /** D12: totals per modality. Absent while every championship is real clubs. */
  modalities: z
    .array(z.strictObject({ modality: z.enum(['RealClubs', 'UltimateTeam', 'Clubs']), ...block }))
    .optional(),
  /** D17: individual career across official Clubs championships with individual statistics. */
  clubsCareer: z.array(publicClubsCareerSchema).optional(),
  /**
   * DP-31: Clubs numbers of each player who played (the team's results in the matches the player played) and the sum
   * with the 1x1 career. Absent while there is no official Clubs championship.
   */
  clubsPlayerCareer: z.strictObject(block).optional(),
  combinedCareer: z.strictObject(block).optional(),
  /** E6: one entry per category that has official results (absent in files published before E6). */
  categories: z.array(publicCategoryStatsSchema).optional(),
});

export const publicDashboardSchema = z.strictObject({
  schemaVersion: z.literal(DASHBOARD_SCHEMA_VERSION),
  generatedAt: datetime,
  currentSeason: z
    .strictObject({
      seasonId: z.uuid(),
      participants: count,
      played: count,
      pending: count,
      goals: count,
      averageGoals: z.number().min(0),
      recentMatchIds: z.array(z.uuid()).max(5),
      upcomingMatchIds: z.array(z.uuid()).max(5),
    })
    .nullable(),
  announcements: z.array(
    z.strictObject({
      id: z.uuid(),
      title: z.string().min(3).max(80),
      body: z.string().min(1).max(500),
      expiresOn: z.iso.date().nullable(),
    }),
  ),
  /** Latest champion banner: club, opponent and the score of the final (one entry per leg). */
  lastChampion: z
    .strictObject({
      season: z.string().min(1).max(140),
      division: z.string().min(1).max(40),
      gameVersion: z.string().min(1).max(80),
      championId: z.uuid(),
      runnerUpId: z.uuid().nullable(),
      club: z.string().min(1).max(80).nullable(),
      crestPath: imagePathSchema.nullable(),
      final: z.array(
        z.strictObject({
          homeId: z.uuid(),
          awayId: z.uuid(),
          homeGoals: count,
          awayGoals: count,
          shootoutWinnerId: z.uuid().nullable(),
        }),
      ),
    })
    .nullable(),
});

export type Outcome = z.infer<typeof outcomeSchema>;
export type PublicPlayerStats = z.infer<typeof publicPlayerStatsSchema>;
export type PublicHighlights = z.infer<typeof publicHighlightsSchema>;
export type PublicStatMatch = z.infer<typeof publicStatMatchSchema>;
export type PublicStats = z.infer<typeof publicStatsSchema>;
export type PublicDashboard = z.infer<typeof publicDashboardSchema>;
export type PublicLeader = z.infer<typeof leaderSchema>;

export function parseStats(data: unknown): PublicStats {
  return publicStatsSchema.parse(data);
}

export function parseDashboard(data: unknown): PublicDashboard {
  return publicDashboardSchema.parse(data);
}

/** Short form labels (V/E/D) shared by admin and public site. */
export const outcomeLabels: Record<Outcome, { short: string; long: string }> = {
  Win: { short: 'V', long: 'Vitória' },
  Draw: { short: 'E', long: 'Empate' },
  Loss: { short: 'D', long: 'Derrota' },
};

/** Highlight cards shown on both dashboards, in display order, with their explanation (tooltip). */
export const highlightCards = [
  {
    key: 'topScorer',
    label: 'Artilheiro',
    unit: ['gol', 'gols'],
    hint: 'Mais gols marcados, somando os placares oficiais.',
  },
  {
    key: 'bestDefence',
    label: 'Melhor defesa',
    unit: ['gol sofrido', 'gols sofridos'],
    hint: 'Menos gols sofridos por jogo.',
  },
  {
    key: 'bestCampaign',
    label: 'Melhor campanha',
    unit: ['ponto', 'pontos'],
    hint: 'Maior aproveitamento de pontos.',
  },
  {
    key: 'mostWins',
    label: 'Mais vitórias',
    unit: ['vitória', 'vitórias'],
    hint: 'Mais vitórias, WO incluído.',
  },
  {
    key: 'longestWinStreak',
    label: 'Sequência de vitórias',
    unit: ['vitória seguida', 'vitórias seguidas'],
    hint: 'Maior número de vitórias seguidas.',
  },
  {
    key: 'longestUnbeatenStreak',
    label: 'Invencibilidade',
    unit: ['jogo sem perder', 'jogos sem perder'],
    hint: 'Maior sequência de jogos sem perder.',
  },
] as const satisfies readonly {
  key: keyof PublicHighlights;
  label: string;
  unit: readonly [one: string, many: string];
  hint: string;
}[];

/** "1 x 0" from one player's side. */
export function formatStatMatch(m: PublicStatMatch): string {
  return `${String(m.goalsFor)} x ${String(m.goalsAgainst)}`;
}

/** "1 gol", "2 gols": picks the singular or plural label. */
export function countLabel(value: number, [one, many]: readonly [string, string]): string {
  return `${String(value)} ${value === 1 ? one : many}`;
}
