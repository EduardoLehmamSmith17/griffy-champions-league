import type { MatchState, PublicDashboard, PublicStats, ResultEventType } from '@griffy/contracts';
import type { PersonView } from './people';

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
  isArchived: boolean;
}

/** D13: the player's Ultimate Team in one game version (optional, one per version). */
export interface UltimateTeam {
  id: string;
  participantId: string;
  gameVersionId: string;
  gameVersion: string;
  name: string;
  crestPath: string | null;
}

/** Shared with the public site: see packages/contracts/src/format.ts. */
export { formatStars, starOptions } from '@griffy/contracts';

// ---------------------------------------------------------------- Competitions (PROMPT 03)

export type TieBreaker = 'Points' | 'GoalDifference' | 'GoalsFor' | 'HeadToHead' | 'Wins' | 'PlayoffMatch';
export type SeasonStatus = 'Draft' | 'Registration' | 'Draw' | 'InProgress' | 'Finished' | 'Archived';
export type CompetitionFormat = 'League' | 'Groups' | 'Knockout' | 'GroupsThenKnockout';
export type PlatformPolicy = 'SamePlatform' | 'CompatiblePlatforms' | 'Free';
export type ClubAllocationMode = 'DrawFromStarPool' | 'AutomaticByStars' | 'Manual';
/** D12. Clubs (Pro Clubs) arrives with teams in a later stage. */
export type Modality = 'RealClubs' | 'UltimateTeam' | 'Clubs';

/** D13: optional squad restrictions of an Ultimate Team championship. */
export interface SquadRules {
  maxSquadOverall?: number | null;
  maxPlayersAboveOverall?: number | null;
  aboveOverall?: number | null;
  rarity?: string | null;
  league?: string | null;
  nationality?: string | null;
  freeText?: string | null;
}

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
  titleWeight?: number | null;
  /** Clubs chosen by hand for the draw; null = every club with the minimum stars. */
  clubPool?: string[] | null;
  /** Entry fee per player, in cents (prize: champion 50%, runner-up 30%, administration 20%). */
  entryFeeCents?: number | null;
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
  category: CompetitionCategory;
  finishedAt: string | null;
  modality: Modality;
  squadRules: SquadRules | null;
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
  isArchived: boolean;
  modality: Modality;
}

export interface Prize {
  entryFeeCents: number;
  entrants: number;
  totalCents: number;
  championCents: number;
  runnerUpCents: number;
  administrationCents: number;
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
  prize?: Prize | null;
}

export interface SeasonPreview {
  canFreeze: boolean;
  divisions: DivisionPreview[];
}

export interface CompetitionTemplate {
  id: string;
  name: string;
  createdAt: string;
  isArchived: boolean;
}

export const seasonStatusLabels: Record<SeasonStatus, string> = {
  Draft: 'Rascunho',
  Registration: 'Inscrições abertas',
  Draw: 'Congelado — aguardando sorteio',
  InProgress: 'Em andamento',
  Finished: 'Encerrado',
  Archived: 'Arquivado',
};

// ---------------------------------------------------------------- Draws (PROMPT 04)

export type DrawStatus = 'Committed' | 'Confirmed' | 'Cancelled' | 'Superseded';

export interface DrawSummary {
  id: string;
  seasonId: string;
  divisionId: string;
  divisionName: string;
  isTest: boolean;
  status: DrawStatus;
  commitment: string;
  inputsHash: string;
  createdAt: string;
  confirmedAt: string | null;
  cancelledAt: string | null;
  cancelReason: string | null;
}

export interface DrawPresentation {
  draw: DrawSummary;
  season: string;
  edition: string;
  gameVersion: string;
  entrants: { id: string; name: string; platform: string; photoPath: string | null }[];
  clubs: {
    id: string;
    name: string;
    shortName: string | null;
    starsTenths: number;
    crestPath: string | null;
    primaryColor: string;
    secondaryColor: string | null;
  }[];
  groups: { name: string; platforms: string[]; participantIds: string[] }[];
  steps: {
    order: number;
    kind: 'group' | 'club';
    participantId: string;
    group: string | null;
    clubId: string | null;
  }[];
  seed: string | null;
}

export const drawStatusAdminLabels: Record<DrawStatus, string> = {
  Committed: 'Preparado (compromisso publicado)',
  Confirmed: 'Confirmado',
  Cancelled: 'Cancelado',
  Superseded: 'Substituído (refeito pelo organizador)',
};

export type MatchStage = 'Group' | 'League' | 'Knockout';
export type { MatchState, ResultEventType };

export interface MatchSide {
  participantId: string;
  name: string;
  platform: string;
  photoPath: string | null;
  club: string | null;
  crestPath: string | null;
}

export interface ResultEvent {
  sequence: number;
  type: ResultEventType;
  homeGoals: number | null;
  awayGoals: number | null;
  shootoutWinnerId: string | null;
  walkoverWinnerId: string | null;
  publicReason: string | null;
  privateNote: string | null;
  recordedAt: string;
}

export interface Evidence {
  id: string;
  isPhoto: boolean;
  url: string | null;
  createdAt: string;
  expiresAt: string;
  /** Squad: D13 screenshot of one player's Ultimate Team squad. */
  kind: 'Result' | 'Squad';
  participantId: string | null;
}

export interface Match {
  id: string;
  divisionId: string;
  stage: MatchStage;
  groupName: string | null;
  round: number;
  leg: number;
  deadline: string | null;
  state: MatchState;
  home: MatchSide;
  away: MatchSide;
  homeGoals: number | null;
  awayGoals: number | null;
  shootoutWinnerId: string | null;
  events: ResultEvent[];
  evidence: Evidence[];
  tieId: string | null;
  roundName: string | null;
  legs: number;
}

export interface ClosingCandidate {
  participantId: string;
  name: string;
}

export interface DivisionClosing {
  divisionId: string;
  division: string;
  format: CompetitionFormat;
  titleWeight: number;
  championId: string | null;
  runnerUpId: string | null;
  thirdId: string | null;
  computed: boolean;
  issue: string | null;
  pendingMatches: number;
  candidates: ClosingCandidate[];
}

export interface ClosingProposal {
  seasonId: string;
  category: CompetitionCategory;
  canClose: boolean;
  divisions: DivisionClosing[];
}

export type CompetitionCategory = 'Main' | 'Cup' | 'Friendly';

export interface HonoursSettings {
  rivalryMinimumMatches: number;
  rankingMinimumMatches: number;
}

export interface WithNames<T> {
  data: T;
  names: Record<string, string>;
  people: Record<string, PersonView>;
}

export interface HistoricalRow {
  line: number;
  season: string;
  division: string;
  gameVersion: string;
  category: CompetitionCategory;
  weight: number;
  podium: string[];
  hadFinal: boolean;
  errors: string[];
}

export interface HistoricalImportResult {
  applied: boolean;
  titles: number;
  fileErrors: string[];
  rows: HistoricalRow[];
}

export interface StandingRow {
  position: number;
  participantId: string;
  name: string;
  played: number;
  wins: number;
  draws: number;
  losses: number;
  goalsFor: number;
  goalsAgainst: number;
  goalDifference: number;
  points: number;
  decidedBy: TieBreaker | null;
  unresolvedTie: boolean;
  penaltyPoints: number;
}

export interface StandingTable {
  divisionId: string;
  division: string;
  group: string | null;
  rows: StandingRow[];
}

export interface SeasonName {
  id: string;
  name: string;
  isDemo: boolean;
}

export interface AdminStats {
  stats: PublicStats;
  names: Record<string, string>;
  seasons: SeasonName[];
  people: Record<string, PersonView>;
}

export interface AdminDashboard {
  dashboard: PublicDashboard;
  season: SeasonName | null;
  people: Record<string, PersonView>;
}

export interface Announcement {
  id: string;
  title: string;
  body: string;
  expiresOn: string | null;
  isDemo: boolean;
  isActive: boolean;
  isArchived: boolean;
  createdAt: string;
}
