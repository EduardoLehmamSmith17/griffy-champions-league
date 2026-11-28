/** DTOs of the local API (Griffy.Application). Enums travel as strings. */

export interface Platform {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
}

export type GameVersionStatus = 'Active' | 'Legacy';

export interface CompatibilityGroup {
  name: string;
  platformIds: string[];
}

export interface GameVersion {
  id: string;
  name: string;
  shortName: string;
  releaseYear: number;
  status: GameVersionStatus;
  compatibilityGroups: CompatibilityGroup[];
}

export type ClubType = 'Club' | 'NationalTeam' | 'Special';

export const clubTypeLabels: Record<ClubType, string> = {
  Club: 'Clube',
  NationalTeam: 'Seleção',
  Special: 'Especial',
};

export interface ClubEdition {
  id: string;
  gameVersionId: string;
  starsTenths: number;
  attack: number | null;
  midfield: number | null;
  defence: number | null;
  overall: number | null;
  source: string;
  collectedAt: string;
  isActive: boolean;
}

export interface Club {
  id: string;
  name: string;
  shortName: string | null;
  country: string | null;
  league: string | null;
  type: ClubType;
  primaryColor: string;
  secondaryColor: string | null;
  crestUrl: string | null;
  isActive: boolean;
  editions: ClubEdition[];
}

export interface ClubImportRow {
  line: number;
  name: string;
  country: string | null;
  league: string | null;
  starsTenths: number;
  action: 'create' | 'update' | 'error';
  errors: string[];
}

export interface ClubImportResult {
  applied: boolean;
  created: number;
  updated: number;
  fileErrors: string[];
  rows: ClubImportRow[];
  hasErrors: boolean;
}

export type ParticipantStatus = 'Active' | 'Inactive' | 'Suspended';

export const participantStatusLabels: Record<ParticipantStatus, string> = {
  Active: 'Ativo',
  Inactive: 'Inativo',
  Suspended: 'Suspenso',
};

export type PlatformIdentityKind = 'Psn' | 'XboxGamertag' | 'EaId' | 'Steam' | 'Nintendo' | 'Other';

export interface PlatformIdentity {
  kind: PlatformIdentityKind;
  value: string;
  publicConsent: boolean;
}

export interface Participant {
  id: string;
  displayName: string;
  fullName: string | null;
  photoUrl: string | null;
  status: ParticipantStatus;
  adminNotes: string | null;
  registeredAt: string;
  isDemo: boolean;
  platformIds: string[];
  identities: PlatformIdentity[];
}

/** 45 → "4,5". Stars are integers in tenths everywhere (ADR-003). */
export function formatStars(tenths: number): string {
  return (tenths / 10).toLocaleString('pt-BR', { minimumFractionDigits: tenths % 10 === 0 ? 0 : 1 });
}

export const starOptions = Array.from({ length: 10 }, (_, i) => 50 - i * 5);

// ---------------------------------------------------------------- Competitions (PROMPT 03)

export type TieBreaker = 'Points' | 'GoalDifference' | 'GoalsFor' | 'HeadToHead' | 'Wins' | 'PlayoffMatch';
export type SeasonStatus = 'Draft' | 'Registration' | 'Draw' | 'InProgress' | 'Finished' | 'Archived';
export type CompetitionFormat = 'League' | 'Groups' | 'Knockout' | 'GroupsThenKnockout';
export type PlatformPolicy = 'SamePlatform' | 'CompatiblePlatforms' | 'Free';
export type ClubAllocationMode = 'DrawFromStarPool' | 'AutomaticByStars' | 'Manual';

export interface ScoringRules {
  pointsWin: number;
  pointsDraw: number;
  pointsLoss: number;
  tieBreakers: TieBreaker[];
  walkoverWinnerGoals: number;
  walkoverLoserGoals: number;
}

export interface KnockoutConfig {
  twoLeggedRounds: boolean;
  singleLegFinal: boolean;
  thirdPlaceMatch: boolean;
}

export interface DivisionConfig {
  format: CompetitionFormat;
  homeAndAway: boolean;
  firstStagePolicy: PlatformPolicy;
  targetGroupSize: number;
  qualifiersPerGroup: number;
  knockout: KnockoutConfig;
  knockoutPolicy: PlatformPolicy;
  clubAllocation: ClubAllocationMode;
  minimumStarsTenths: number;
  uniqueClubPerDivision: boolean;
  roundDeadlineDays: number | null;
}

export interface Registration {
  participantId: string;
  platformId: string;
  clubEditionId: string | null;
}

export interface PlatformMerge {
  platformIds: string[];
  publicReason: string;
}

export interface Division {
  id: string;
  name: string;
  order: number;
  config: DivisionConfig;
  registrations: Registration[];
  platformMerges: PlatformMerge[];
}

export interface Season {
  id: string;
  name: string;
  edition: string;
  gameVersionId: string;
  description: string | null;
  startDate: string | null;
  endDate: string | null;
  status: SeasonStatus;
  isDemo: boolean;
  rules: ScoringRules;
  divisions: Division[];
  frozenAt: string | null;
  frozenConfigHash: string | null;
  clonedFromSeasonId: string | null;
}

export interface SeasonSummary {
  id: string;
  name: string;
  edition: string;
  gameVersionId: string;
  gameVersionName: string;
  status: SeasonStatus;
  isDemo: boolean;
  registrations: number;
  frozenAt: string | null;
}

export interface DivisionPreview {
  divisionId: string;
  name: string;
  entrants: number;
  platforms: { platform: string; entrants: number }[];
  pools: { platforms: string[]; entrants: number; groupSizes: number[] }[];
  groupStageMatches: number;
  knockoutQualifiers: number;
  knockoutMatches: number;
  byes: number;
  clubPool: {
    guaranteed: number;
    cutoffStarsTenths: number | null;
    cutoffBandSize: number;
    cutoffSlots: number;
  } | null;
  issues: string[];
}

export interface SeasonPreview {
  canFreeze: boolean;
  divisions: DivisionPreview[];
}

export interface CompetitionTemplate {
  id: string;
  name: string;
  createdAt: string;
}

export const seasonStatusLabels: Record<SeasonStatus, string> = {
  Draft: 'Rascunho',
  Registration: 'Inscrições abertas',
  Draw: 'Congelado — aguardando sorteio',
  InProgress: 'Em andamento',
  Finished: 'Encerrado',
  Archived: 'Arquivado',
};
