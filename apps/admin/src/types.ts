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

/** D16: long event (days) or short tournament (one day). */
export type EventType = 'MultiDay' | 'ShortTournament';

export const eventTypeLabels: Record<EventType, string> = {
  MultiDay: 'Evento longo',
  ShortTournament: 'Tiro curto',
};

/** D16: schedule parameters (defaults: 5 min tolerance, 10 min max interval, 20 min match, 2 h roster deadline). */
export interface ScheduleSettings {
  toleranceMinutes: number;
  maxIntervalMinutes: number;
  matchMinutes: number;
  rosterDeadlineHours: number;
  /** D18: check-in opens this many minutes before kick-off (0 = no check-in). */
  checkInMinutes: number;
  /** D18: captains/participants send results through their link. */
  competitorResults: boolean;
}

export const defaultSchedule: ScheduleSettings = {
  toleranceMinutes: 5,
  maxIntervalMinutes: 10,
  matchMinutes: 20,
  rosterDeadlineHours: 2,
  checkInMinutes: 0,
  competitorResults: false,
};

/** D14: squad parameters of a Clubs championship (null means no limit). */
export interface ClubsRules {
  minOnField: number | null;
  minRoster: number | null;
  maxRoster: number | null;
  goalkeeperRequired: boolean;
  transferWindowStart: string | null;
  transferWindowEnd: string | null;
  /** D17: match sheets and individual rankings (off by default). */
  individualStats: boolean;
}

export const defaultClubsRules: ClubsRules = {
  minOnField: null,
  minRoster: null,
  maxRoster: null,
  goalkeeperRequired: false,
  transferWindowStart: null,
  transferWindowEnd: null,
  individualStats: false,
};

/** D14: a Clubs team (registered by the organizer). */
export interface Team {
  id: string;
  name: string;
  shortName: string;
  primaryColor: string;
  secondaryColor: string | null;
  platformId: string;
  crestPath: string | null;
  isDemo: boolean;
  isArchived: boolean;
}

export type PlayerPosition = 'Goalkeeper' | 'Defender' | 'Midfielder' | 'Forward';
export type RosterRole = 'Player' | 'Captain' | 'ViceCaptain';

/** Permanent Pro Clubs squad: the player is linked to one team at a time in the register. */
export interface TeamMember {
  id: string;
  teamId: string;
  participantId: string;
  name: string;
  photoPath: string | null;
  position: PlayerPosition;
  role: RosterRole;
  joinedAt: string;
}

export interface RosterEntry {
  id: string;
  teamId: string;
  participantId: string;
  name: string;
  photoPath: string | null;
  position: PlayerPosition;
  role: RosterRole;
  joinedAt: string;
  leftAt: string | null;
}

/** D17: one player in the lineup of a match sheet. */
export interface SheetLine {
  participantId: string;
  teamId: string;
  goals: number;
  assists: number;
  goalkeeper: boolean;
}

export interface MatchSheet {
  matchId: string;
  lines: SheetLine[];
  homeOwnGoals: number;
  awayOwnGoals: number;
  manOfTheMatchId: string | null;
  updatedAt: string;
  /** False when the score changed after the sheet: it stays out of the rankings until fixed. */
  consistent: boolean;
}

export interface IndividualPlayer {
  participantId: string;
  name: string;
  teamId: string;
  team: string;
  matches: number;
  goals: number;
  assists: number;
  manOfTheMatch: number;
}

export interface GoalkeeperRank {
  participantId: string;
  name: string;
  teamId: string;
  team: string;
  matches: number;
  goalsConceded: number;
  average: number;
}

export interface AllStar {
  participantId: string;
  name: string;
  position: PlayerPosition;
}

export interface IndividualStats {
  enabled: boolean;
  players: IndividualPlayer[];
  goalkeepers: GoalkeeperRank[];
  suggestion: AllStar[];
  /** The organizer's adjustment; null while the suggestion is used. */
  selection: AllStar[] | null;
  inconsistentMatchIds: string[];
}

export interface MatchEligibility {
  matchId: string;
  teamId: string;
  eligible: string[];
  notEligible: string[];
}

export interface TeamHistory {
  seasonId: string;
  season: string;
  teamId: string;
  team: string;
  role: RosterRole;
  joinedAt: string;
  leftAt: string | null;
}

export interface GridMatch {
  id: string;
  home: string;
  away: string;
  round: number;
  groupName: string | null;
}

export interface GridPlan {
  slots: { number: number; start: string; end: string; matches: GridMatch[] }[];
  end: string;
  fits: boolean;
  issues: string[];
  matchMinutes: number;
  applied: boolean;
}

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
  /** E3 tiered pool: highest stars of this competition's band; null = 5★. */
  maximumStarsTenths?: number | null;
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
  eventType: EventType;
  schedule: ScheduleSettings;
  clubsRules: ClubsRules | null;
  /** R5 (D21): when true, an eliminated player stays held here until the championship finishes. */
  keepActiveUntilFinished: boolean;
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
  eventType: EventType;
  /** MVP 3 (D20): event of the championship (a standalone event has the championship's id). */
  eventId: string;
  role: CompetitionRole;
}

// ---------------------------------------------------------------- Events (MVP 3, D20)

export type CompetitionRole = 'Main' | 'Parallel' | 'Division' | 'Final';
export type EventKind =
  'Standalone' | 'ParallelIndependent' | 'ParallelWithFinal' | 'Divisions' | 'MixedModality';

export interface EventCompetition {
  seasonId: string;
  name: string;
  edition: string;
  role: CompetitionRole;
  modality: Modality;
  status: SeasonStatus;
  registrations: number;
  isArchived: boolean;
  /** E4: level of a series (1 = Série A). */
  level: number | null;
}

export interface LeagueEvent {
  id: string;
  name: string;
  description: string | null;
  kind: EventKind;
  isArchived: boolean;
  createdAt: string;
  competitions: EventCompetition[];
  clubPool: ClubPoolMode;
  /** E4: how many go up and down between series in the next edition. */
  promotion: number;
  relegation: number;
}

// ---------------------------------------------------------------- Finals (MVP 3, E4)

export type NormalizedCriterion =
  'PointsRate' | 'GoalDifferencePerMatch' | 'GoalsForPerMatch' | 'GriffyRating';

export const criterionLabels: Record<NormalizedCriterion, string> = {
  PointsRate: 'Aproveitamento de pontos',
  GoalDifferencePerMatch: 'Saldo de gols por jogo',
  GoalsForPerMatch: 'Gols marcados por jogo',
  GriffyRating: 'Griffy Rating da categoria',
};

/** E6 (DP-52): current Griffy Rating of a competitor in one category (absent = 1500, no matches yet). */
export interface Rating {
  participantId: string;
  rating: number;
  played: number;
}

export type ClubConflictRule = 'Mirror' | 'CampaignPriority' | 'ConflictDraw' | 'GeneralRedraw';

export const clubConflictLabels: Record<ClubConflictRule, string> = {
  Mirror: 'Espelho — cada um leva o clube da sua chave',
  CampaignPriority: 'Prioridade — melhor campanha fica com o clube; os outros sorteiam',
  ConflictDraw: 'Sorteio do conflito — todos os envolvidos sorteiam clube novo',
  GeneralRedraw: 'Novo sorteio geral para todos os finalistas',
};

export interface QualificationRules {
  perCompetition: number;
  bestOf: number;
  criteria: NormalizedCriterion[];
  clubConflict: ClubConflictRule;
  invites: string[];
}

export interface FinalCandidate {
  id: string;
  name: string;
}

export interface FinalSlot {
  kind: 'Position' | 'Best' | 'Invite';
  sourceSeasonId: string | null;
  source: string | null;
  number: number;
  participantId: string | null;
  name: string | null;
  substitute: boolean;
  pending: string | null;
  tied: FinalCandidate[];
}

export interface FinalDecision {
  id: string;
  kind: 'Decline' | 'PlayoffWinner';
  participantId: string;
  name: string;
  tied: FinalCandidate[];
  publicNote: string;
  createdAt: string;
  isActive: boolean;
}

export interface EventFinal {
  seasonId: string;
  name: string;
  status: SeasonStatus;
  rules: QualificationRules;
  complete: boolean;
  slots: FinalSlot[];
  decisions: FinalDecision[];
  needClub: FinalCandidate[];
  pendingClubDrawId: string | null;
}

export interface NextEditionResult {
  event: LeagueEvent;
  warnings: string[];
}

/** E3: how the Real Clubs parallels of an event get their clubs. */
export type ClubPoolMode = 'Separate' | 'Shared' | 'Tiered';

export const clubPoolLabels: Record<ClubPoolMode, string> = {
  Separate: 'Separado — cada chave monta o próprio pool',
  Shared: 'Compartilhado — os mesmos clubes em todas as chaves',
  Tiered: 'Escalonado — cada chave na sua faixa de estrelas',
};

export type DistributionMode = 'random' | 'zigzag';

export interface DistributionMember {
  id: string;
  name: string;
  platform: string;
}

/** E3: verifiable distribution of players between the parallels of an event. */
export interface Distribution {
  id: string;
  eventId: string;
  status: 'Committed' | 'Confirmed' | 'Cancelled' | 'Superseded';
  mode: DistributionMode;
  byPlatform: boolean;
  players: number;
  commitment: string;
  inputsHash: string;
  createdAt: string;
  confirmedAt: string | null;
  cancelledAt: string | null;
  cancelReason: string | null;
  targets: { seasonId: string; name: string; members: DistributionMember[] }[];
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
  /** UT: team = the player's UT team and its crest. Clubs: team = the captain's name and photo. */
  entrants: {
    id: string;
    name: string;
    platform: string;
    photoPath: string | null;
    team?: string | null;
    teamImagePath?: string | null;
  }[];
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
  modality?: Modality;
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
  kind: 'Result' | 'Squad' | 'Sheet';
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
  /** D16: kick-off (UTC instant); null when the match has no set time. */
  scheduledAt: string | null;
  /** D16: past kick-off + tolerance without a result; the organizer confirms the walkover. */
  walkoverPending: boolean;
  /** D18: competitors that checked in (team or participant ids). */
  checkedIn?: string[] | null;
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

/** ADR-007 / D15: signed link of a team (captain, players) or of a 1x1 participant (competitor). */
export type InviteKind = 'Captain' | 'Player' | 'Competitor';

export interface Invite {
  id: string;
  kind: InviteKind;
  seasonId: string;
  teamId: string;
  team: string;
  createdAt: string;
  expiresAt: string;
  maxUses: number;
  revokedAt: string | null;
  active: boolean;
  fromCaptain: boolean;
  received: number;
}

export interface InviteCreated {
  invite: Invite;
  link: string;
}

export type SubmissionKind =
  'PlayerRegistration' | 'TeamCrest' | 'TeamProfile' | 'CheckIn' | 'MatchResult' | 'PlayerInvite';

export type InboxStatus = 'Pending' | 'Approved' | 'Rejected';

export type ResultAgreement = 'OneSide' | 'Agree' | 'Diverge';

export interface InboxItem {
  id: string;
  kind: SubmissionKind;
  inviteId: string;
  teamId: string;
  team: string;
  status: InboxStatus;
  reason: string | null;
  payload: Record<string, unknown>;
  hasImage: boolean;
  submittedAt: string;
  pulledAt: string;
  decidedAt: string | null;
  automatic: boolean;
  match: string | null;
  agreement: ResultAgreement | null;
  warnings: string[] | null;
}

export interface PullResult {
  received: number;
  refused: number;
  alreadyHere: number;
  applied: number;
}
