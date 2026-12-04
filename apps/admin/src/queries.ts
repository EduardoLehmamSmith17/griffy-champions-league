import { useQuery } from '@tanstack/react-query';
import { apiFetch } from './api';
import type {
  Club,
  CompetitionTemplate,
  GameVersion,
  Participant,
  Platform,
  SeasonSummary,
  Team,
  TeamMember,
  UltimateTeam,
} from './types';

export const keys = {
  platforms: ['platforms'] as const,
  versions: ['game-versions'] as const,
  clubs: ['clubs'] as const,
  participants: ['participants'] as const,
  ultimateTeams: ['ultimate-teams'] as const,
  teams: ['teams'] as const,
  teamMembers: ['team-members'] as const,
};

/** D17: match sheets of a championship. */
export const sheetsKey = (seasonId: string) => ['sheets', seasonId] as const;

/** D14: Clubs teams. */
export const useTeams = () =>
  useQuery({ queryKey: keys.teams, queryFn: () => apiFetch<Team[]>('/api/teams') });

/** Permanent Pro Clubs squads (one team per player). */
export const useTeamMembers = () =>
  useQuery({ queryKey: keys.teamMembers, queryFn: () => apiFetch<TeamMember[]>('/api/team-members') });

export const usePlatforms = () =>
  useQuery({ queryKey: keys.platforms, queryFn: () => apiFetch<Platform[]>('/api/platforms') });

export const useGameVersions = () =>
  useQuery({ queryKey: keys.versions, queryFn: () => apiFetch<GameVersion[]>('/api/game-versions') });

/** D13: Ultimate Team of each player per game version. */
export const useUltimateTeams = () =>
  useQuery({ queryKey: keys.ultimateTeams, queryFn: () => apiFetch<UltimateTeam[]>('/api/ultimate-teams') });

export const useClubs = () =>
  useQuery({ queryKey: keys.clubs, queryFn: () => apiFetch<Club[]>('/api/clubs') });

export const useSeasons = () =>
  useQuery({ queryKey: ['seasons'], queryFn: () => apiFetch<SeasonSummary[]>('/api/seasons') });

export const useTemplates = () =>
  useQuery({
    queryKey: ['competition-templates'],
    queryFn: () => apiFetch<CompetitionTemplate[]>('/api/competition-templates'),
  });

export const useParticipants = () =>
  useQuery({ queryKey: keys.participants, queryFn: () => apiFetch<Participant[]>('/api/participants') });

/** E8: words flagged in names (warning only). */
export const useFlaggedTerms = () =>
  useQuery({
    queryKey: ['flagged-terms'],
    queryFn: () => apiFetch<{ terms: string[] }>('/api/settings/flagged-terms'),
    select: (data) => data.terms,
  });
