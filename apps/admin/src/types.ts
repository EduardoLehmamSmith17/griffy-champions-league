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
