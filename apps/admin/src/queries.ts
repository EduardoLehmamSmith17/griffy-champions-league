import { useQuery } from '@tanstack/react-query';
import { apiFetch } from './api';
import type {
  Club,
  CompetitionTemplate,
  GameVersion,
  Participant,
  Platform,
  SeasonSummary,
  UltimateTeam,
} from './types';

export const keys = {
  platforms: ['platforms'] as const,
  versions: ['game-versions'] as const,
  clubs: ['clubs'] as const,
  participants: ['participants'] as const,
  ultimateTeams: ['ultimate-teams'] as const,
};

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
