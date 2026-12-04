import { z } from 'zod';
import { competitionCategorySchema, modalitySchema } from './seasons';

/**
 * Hall of Fame (hall-of-fame.json) and rivalries (rivalries.json). Mirror of
 * Griffy.Application.Publishing.PublicHallOfFame / PublicRivalries (C#), checked against
 * fixtures/hall-of-fame.example.json and fixtures/rivalries.example.json. Rankings and labels are calculated by
 * the API; the sites only display them, always with the numbers behind them.
 */
export const HALL_OF_FAME_SCHEMA_VERSION = 1;
export const RIVALRIES_SCHEMA_VERSION = 1;

const datetime = z.iso.datetime({ offset: true });
const count = z.number().int().min(0);

export const rankingKeySchema = z.enum([
  'champions',
  'finals',
  'runnersUp',
  'participations',
  'wins',
  'goals',
  'percentage',
  'matches',
]);

const rankingSchema = z.strictObject({
  key: rankingKeySchema,
  entries: z.array(
    z.strictObject({
      position: z.number().int().min(1),
      participantId: z.uuid(),
      value: z.number(),
      tiebreak: z.array(z.number().int()),
      composition: z.array(z.strictObject({ label: z.string().min(1).max(200), value: z.string().max(20) })),
    }),
  ),
});

export const publicHallOfFameSchema = z.strictObject({
  schemaVersion: z.literal(HALL_OF_FAME_SCHEMA_VERSION),
  generatedAt: datetime,
  rankingMinimumMatches: count,
  rankings: z.array(rankingSchema),
  podiums: z.array(
    z.strictObject({
      season: z.string().min(1).max(140),
      division: z.string().min(1).max(40),
      gameVersion: z.string().min(1).max(80),
      category: competitionCategorySchema,
      weight: z.number().int().min(1).max(5),
      hadFinal: z.boolean(),
      championId: z.uuid(),
      runnerUpId: z.uuid().nullable(),
      thirdId: z.uuid().nullable(),
      source: z.enum(['Computed', 'Organizer', 'Historical']),
      publicReason: z.string().max(500).nullable(),
      recordedAt: datetime,
      /** DP-30: modality of the championship (absent in files published before MVP 2 = real clubs). */
      modality: modalitySchema.optional(),
    }),
  ),
  revoked: z.array(
    z.strictObject({
      season: z.string().min(1).max(140),
      division: z.string().min(1).max(40),
      position: z.number().int().min(1).max(3),
      participantId: z.uuid(),
      revokedAt: datetime,
      reason: z.string().max(500),
    }),
  ),
  /**
   * DP-30 (03/12/2026): the same rankings per modality; `rankings` above sums every modality (Clubs titles and
   * numbers count for each player who played, DP-31). Absent while there is only one modality.
   */
  byModality: z
    .array(z.strictObject({ modality: modalitySchema, rankings: z.array(rankingSchema) }))
    .optional(),
});

const scoreSchema = z.strictObject({ a: count, b: count });

export const publicRivalriesSchema = z.strictObject({
  schemaVersion: z.literal(RIVALRIES_SCHEMA_VERSION),
  generatedAt: datetime,
  minimumMatches: count,
  dominancePercent: z.number().int().min(1).max(100),
  rivalries: z.array(
    z.strictObject({
      playerA: z.uuid(),
      playerB: z.uuid(),
      matches: count,
      winsA: count,
      winsB: count,
      draws: count,
      goalsA: count,
      goalsB: count,
      recent: z.array(scoreSchema).max(5),
      biggestWinA: scoreSchema.nullable(),
      biggestWinB: scoreSchema.nullable(),
      frequentScores: z.array(z.strictObject({ a: count, b: count, count: count })).max(3),
      seasons: z.array(z.string().min(1).max(140)),
      gameVersions: z.array(z.string().min(1).max(80)),
      label: z.enum(['Balanced', 'Dominance']).nullable(),
      dominant: z.uuid().nullable(),
    }),
  ),
});

export type PublicHallOfFame = z.infer<typeof publicHallOfFameSchema>;
export type PublicRanking = PublicHallOfFame['rankings'][number];
export type PublicPodium = PublicHallOfFame['podiums'][number];
export type PublicRivalries = z.infer<typeof publicRivalriesSchema>;
export type PublicRivalry = PublicRivalries['rivalries'][number];
export type RankingKey = z.infer<typeof rankingKeySchema>;

export function parseHallOfFame(data: unknown): PublicHallOfFame {
  return publicHallOfFameSchema.parse(data);
}

export function parseRivalries(data: unknown): PublicRivalries {
  return publicRivalriesSchema.parse(data);
}

/** Ranking titles and explanations shared by admin and public site (PRD §11, DP-13). */
export const rankingInfo: Record<
  RankingKey,
  { title: string; unit: readonly [one: string, many: string]; hint: string }
> = {
  champions: {
    title: 'Maiores campeões',
    unit: ['ponto de título', 'pontos de título'],
    hint: 'Soma dos pesos dos títulos (divisão 1 = 5★, divisões inferiores menos, copa conforme as estrelas). Desempate: nº de títulos, vices e participações.',
  },
  finals: {
    title: 'Mais finais',
    unit: ['final', 'finais'],
    hint: 'Finais disputadas (campeão ou vice em campeonatos com final).',
  },
  runnersUp: { title: 'Mais vices', unit: ['vice', 'vices'], hint: 'Segundos lugares.' },
  participations: {
    title: 'Mais participações',
    unit: ['campeonato', 'campeonatos'],
    hint: 'Campeonatos disputados (amistosos fora).',
  },
  wins: {
    title: 'Mais vitórias',
    unit: ['vitória', 'vitórias'],
    hint: 'Vitórias em partidas oficiais, WO incluído.',
  },
  goals: {
    title: 'Maior artilheiro',
    unit: ['gol', 'gols'],
    hint: 'Gols marcados em partidas oficiais (placar).',
  },
  percentage: {
    title: 'Melhor aproveitamento',
    unit: ['%', '%'],
    hint: 'Pontos ganhos ÷ pontos possíveis, com mínimo de partidas configurado pelo organizador.',
  },
  matches: { title: 'Mais jogos', unit: ['jogo', 'jogos'], hint: 'Partidas oficiais disputadas.' },
};

/** Rivalry label text, always shown with the numbers (decided on 28/11/2026). */
export function rivalryLabel(
  r: Pick<PublicRivalry, 'label' | 'dominant' | 'playerA' | 'playerB'>,
  nameOf: (id: string) => string,
): string | null {
  if (r.label === 'Balanced') return 'Rivalidade equilibrada';
  if (r.label === 'Dominance' && r.dominant) {
    const other = r.dominant === r.playerA ? r.playerB : r.playerA;
    return `${nameOf(r.dominant)} é carrasco de ${nameOf(other)} (freguesia)`;
  }
  return null;
}
