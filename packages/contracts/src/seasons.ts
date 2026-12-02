import { z } from 'zod';
import { imagePathSchema } from './participants';

/**
 * Public championships (seasons.json). Mirror of Griffy.Application.Publishing.PublicSeasons (C#),
 * checked against fixtures/seasons.example.json. Drafts and demo seasons are never published.
 */
export const SEASONS_SCHEMA_VERSION = 1;

export const tieBreakerSchema = z.enum([
  'Points',
  'GoalDifference',
  'GoalsFor',
  'HeadToHead',
  'Wins',
  'PlayoffMatch',
]);
export const seasonStatusSchema = z.enum(['Registration', 'Draw', 'InProgress', 'Finished', 'Archived']);
export const competitionCategorySchema = z.enum(['Main', 'Cup', 'Friendly']);
export const formatSchema = z.enum(['League', 'Groups', 'Knockout', 'GroupsThenKnockout']);
export const platformPolicySchema = z.enum(['SamePlatform', 'CompatiblePlatforms', 'Free']);
export const clubAllocationSchema = z.enum(['DrawFromStarPool', 'AutomaticByStars', 'Manual']);

export const publicSeasonSchema = z.strictObject({
  id: z.uuid(),
  name: z.string().min(1).max(80),
  edition: z.string().min(1).max(40),
  gameVersion: z.string().min(1).max(80),
  status: seasonStatusSchema,
  category: competitionCategorySchema,
  frozenAt: z.iso.datetime({ offset: true }).nullable(),
  rulesHash: z
    .string()
    .regex(/^[a-f0-9]{64}$/)
    .nullable(),
  rules: z.strictObject({
    pointsWin: z.number().int(),
    pointsDraw: z.number().int(),
    pointsLoss: z.number().int(),
    tieBreakers: z.array(tieBreakerSchema),
    walkoverWinnerGoals: z.number().int(),
    walkoverLoserGoals: z.number().int(),
  }),
  divisions: z.array(
    z.strictObject({
      id: z.uuid(),
      name: z.string().min(1).max(40),
      format: formatSchema,
      homeAndAway: z.boolean(),
      firstStagePolicy: platformPolicySchema,
      targetGroupSize: z.number().int(),
      qualifiersPerGroup: z.number().int(),
      twoLeggedKnockout: z.boolean(),
      singleLegFinal: z.boolean(),
      thirdPlaceMatch: z.boolean(),
      clubAllocation: clubAllocationSchema,
      titleWeight: z.number().int().min(1).max(5),
      platformMerges: z.array(
        z.strictObject({
          platforms: z.array(z.string().min(1).max(20)),
          publicReason: z.string().min(1).max(500),
        }),
      ),
      groups: z.array(
        z.strictObject({
          name: z.string().min(1).max(4),
          platforms: z.array(z.string().min(1).max(20)),
          participantIds: z.array(z.uuid()),
        }),
      ),
      entrants: z.array(
        z.strictObject({
          participantId: z.uuid(),
          displayName: z.string().min(1).max(40),
          platform: z.string().min(1).max(20),
          club: z.string().min(1).max(80).nullable(),
          clubDefinedByOrganizer: z.boolean(),
          crestPath: imagePathSchema.nullable(),
        }),
      ),
      /** Knockout tree (DP-22): sides, aggregate and winner calculated by the engine. Empty before the knockout. */
      bracket: z.array(
        z.strictObject({
          id: z.string().min(1).max(12),
          roundName: z.string().min(1).max(40),
          roundOrder: z.number().int().min(0),
          legs: z.number().int().min(1).max(2),
          homeId: z.uuid().nullable(),
          awayId: z.uuid().nullable(),
          homeGoals: z.number().int().min(0).nullable(),
          awayGoals: z.number().int().min(0).nullable(),
          shootoutWinnerId: z.uuid().nullable(),
          winnerId: z.uuid().nullable(),
        }),
      ),
      /** Prize money in cents (entry fee × entrants; 50% / 30% / 20%). Absent when the division has no entry fee. */
      prize: z
        .strictObject({
          entryFeeCents: z.number().int().min(0),
          totalCents: z.number().int().min(0),
          championCents: z.number().int().min(0),
          runnerUpCents: z.number().int().min(0),
          administrationCents: z.number().int().min(0),
        })
        .optional(),
    }),
  ),
});

export const publicSeasonsSchema = z.strictObject({
  schemaVersion: z.literal(SEASONS_SCHEMA_VERSION),
  generatedAt: z.iso.datetime({ offset: true }),
  seasons: z.array(publicSeasonSchema),
});

export type PublicSeason = z.infer<typeof publicSeasonSchema>;
export type PublicSeasons = z.infer<typeof publicSeasonsSchema>;

export function parseSeasons(data: unknown): PublicSeasons {
  return publicSeasonsSchema.parse(data);
}

export const tieBreakerLabels: Record<z.infer<typeof tieBreakerSchema>, string> = {
  Points: 'Pontos',
  GoalDifference: 'Saldo de gols',
  GoalsFor: 'Gols marcados',
  HeadToHead: 'Confronto direto',
  Wins: 'Vitórias',
  PlayoffMatch: 'Partida de desempate',
};

export const seasonStatusLabels: Record<z.infer<typeof seasonStatusSchema>, string> = {
  Registration: 'Inscrições abertas',
  Draw: 'Aguardando sorteio',
  InProgress: 'Em andamento',
  Finished: 'Encerrado',
  Archived: 'Arquivado',
};

export const formatLabels: Record<z.infer<typeof formatSchema>, string> = {
  League: 'Pontos corridos',
  Groups: 'Fase de grupos',
  Knockout: 'Mata-mata',
  GroupsThenKnockout: 'Grupos + mata-mata',
};

export const platformPolicyLabels: Record<z.infer<typeof platformPolicySchema>, string> = {
  SamePlatform: 'Somente mesma plataforma',
  CompatiblePlatforms: 'Plataformas compatíveis (crossplay)',
  Free: 'Livre',
};

export const clubAllocationLabels: Record<z.infer<typeof clubAllocationSchema>, string> = {
  DrawFromStarPool: 'Sorteio por estrelas',
  AutomaticByStars: 'Automático por estrelas',
  Manual: 'Definido pela organização',
};

export const competitionCategoryLabels: Record<z.infer<typeof competitionCategorySchema>, string> = {
  Main: 'Principal',
  Cup: 'Copa',
  Friendly: 'Amistoso',
};

export type PublicBracketTie = z.infer<typeof publicSeasonSchema>['divisions'][number]['bracket'][number];
