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
/** D12. Absent in the JSON for real clubs (MVP 1 shape), so older sites keep reading the data. */
export const modalitySchema = z.enum(['RealClubs', 'UltimateTeam', 'Clubs']);
export type Modality = z.infer<typeof modalitySchema>;

const overall = z.number().int().min(40).max(99);
/** D13: optional squad restrictions of an Ultimate Team championship (checked by squad screenshots). */
export const squadRulesSchema = z.strictObject({
  maxSquadOverall: overall.nullable(),
  maxPlayersAboveOverall: z.number().int().min(0).max(23).nullable(),
  aboveOverall: overall.nullable(),
  rarity: z.string().min(1).max(120).nullable(),
  league: z.string().min(1).max(120).nullable(),
  nationality: z.string().min(1).max(120).nullable(),
  freeText: z.string().min(1).max(1000).nullable(),
});
export type SquadRules = z.infer<typeof squadRulesSchema>;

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
  modality: z.enum(['UltimateTeam', 'Clubs']).optional(),
  squadRules: squadRulesSchema.optional(),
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

/** Modality of a published championship: real clubs when the field is absent. */
export function seasonModality(season: { modality?: Modality | undefined }): Modality {
  return season.modality ?? 'RealClubs';
}

export const modalityLabels: Record<Modality, string> = {
  RealClubs: 'Clubes reais',
  UltimateTeam: 'Ultimate Team',
  Clubs: 'Clubs (Pro Clubs)',
};

/** D13: squad restrictions in plain words (same lines as the regulation). Empty rules mean a free squad. */
export function squadRuleLines(rules: SquadRules | undefined | null): string[] {
  if (!rules) return ['Elenco livre: sem restrições de overall, raridade, liga ou nacionalidade.'];
  const lines: string[] = [];
  if (rules.maxSquadOverall != null)
    lines.push(`Overall máximo do elenco: ${String(rules.maxSquadOverall)}.`);
  if (rules.maxPlayersAboveOverall != null && rules.aboveOverall != null)
    lines.push(
      `No máximo ${String(rules.maxPlayersAboveOverall)} jogador(es) com overall acima de ${String(rules.aboveOverall)}.`,
    );
  if (rules.rarity) lines.push(`Raridade: ${rules.rarity}.`);
  if (rules.league) lines.push(`Liga: ${rules.league}.`);
  if (rules.nationality) lines.push(`Nacionalidade: ${rules.nationality}.`);
  if (rules.freeText) lines.push(rules.freeText);
  return lines.length > 0 ? lines : squadRuleLines(null);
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
