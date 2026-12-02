import { useQuery } from '@tanstack/react-query';
import { unknownPerson, type Person, type PersonOf } from '@griffy/ui';
import {
  parseDashboard,
  parseHallOfFame,
  parseManifest,
  parseMatches,
  parseParticipants,
  parseRegulations,
  parseRivalries,
  parseSeasons,
  parseStandings,
  parseStats,
  parseTransparency,
  type PublicDashboard,
  type PublicHallOfFame,
  type PublicManifest,
  type PublicMatches,
  type PublicParticipants,
  type PublicRegulations,
  type PublicRivalries,
  type PublicSeasons,
  type PublicStandings,
  type PublicStats,
  type PublicTransparency,
} from '@griffy/contracts';

const dataUrl = import.meta.env.VITE_PUBLIC_DATA_URL as string;

export class DataNotPublishedError extends Error {
  constructor() {
    super('Nenhum dado publicado ainda.');
  }
}

/** URL of a published image. Paths are validated by the contract (hash-named .webp under images/). */
export function imageUrl(path: string | null): string | null {
  return path ? `${dataUrl}/${path}` : null;
}

/**
 * The manifest is always revalidated; every other file is requested with its content hash (?v=), so a new
 * publication is a new address (no stale copy in the browser or the edge) and an unchanged file stays cached.
 */
async function fetchJson(key: string, signal?: AbortSignal, version?: string): Promise<unknown> {
  const url = version ? `${dataUrl}/${key}?v=${version.slice(0, 16)}` : `${dataUrl}/${key}`;
  const response = await fetch(url, {
    signal: signal ?? null,
    cache: version ? 'default' : 'no-cache',
    credentials: 'omit',
  });
  if (response.status === 404) throw new DataNotPublishedError();
  if (!response.ok) throw new Error(`Falha ao carregar dados públicos (${response.status}).`);
  return response.json();
}

/** Reads the public manifest. Every JSON is validated against the shared contract before use (D10). */
export async function fetchManifest(signal?: AbortSignal): Promise<PublicManifest> {
  return parseManifest(await fetchJson('manifest.json', signal));
}

const retry = (count: number, error: Error) => !(error instanceof DataNotPublishedError) && count < 2;

/** How often an open page checks for a new publication (also checked when the tab gets focus). */
export const MANIFEST_REFRESH_MS = 15_000;

export function useManifest() {
  return useQuery({
    queryKey: ['manifest'],
    queryFn: ({ signal }) => fetchManifest(signal),
    retry,
    staleTime: 0,
    refetchInterval: MANIFEST_REFRESH_MS,
    refetchOnWindowFocus: true,
  });
}

/**
 * Reads one published file. Files are only read when the manifest lists them, with the manifest's version hash
 * as cache key; a file not listed yet means "nothing published" (empty value), never an error.
 */
function usePublishedFile<T>(name: string, parse: (data: unknown) => T, empty: (generatedAt: string) => T) {
  const manifest = useManifest();
  const file = manifest.data?.files[name];
  // Nothing published yet (manifest 404): every page shows its empty state instead of loading forever.
  const notPublished = manifest.error instanceof DataNotPublishedError;
  return useQuery<T>({
    queryKey: [name, file?.sha256],
    enabled: manifest.isSuccess || notPublished,
    queryFn: async ({ signal }) =>
      file ? parse(await fetchJson(file.path, signal, file.sha256)) : empty(manifest.data?.generatedAt ?? ''),
    retry,
    // Keyed by the content hash: the data of a given hash never changes.
    staleTime: Infinity,
    placeholderData: (previous) => previous,
  });
}

export const useParticipants = () =>
  usePublishedFile<PublicParticipants>('participants', parseParticipants, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    participants: [],
  }));

export const useSeasons = () =>
  usePublishedFile<PublicSeasons>('seasons', parseSeasons, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    seasons: [],
  }));

export const useTransparency = () =>
  usePublishedFile<PublicTransparency>('transparency', parseTransparency, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    draws: [],
  }));

export const useMatches = () =>
  usePublishedFile<PublicMatches>('matches', parseMatches, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    matches: [],
  }));

export const useStandings = () =>
  usePublishedFile<PublicStandings>('standings', parseStandings, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    tables: [],
    penalties: [],
  }));

export const useStats = () =>
  usePublishedFile<PublicStats>('stats', parseStats, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    seasons: [],
    career: {
      players: [],
      highlights: {
        matches: 0,
        goals: 0,
        averageGoals: 0,
        topScorer: null,
        bestDefence: null,
        mostWins: null,
        mostPlayed: null,
        bestCampaign: null,
        longestWinStreak: null,
        longestUnbeatenStreak: null,
        biggestWin: null,
      },
    },
    versions: [],
  }));

export const useDashboard = () =>
  usePublishedFile<PublicDashboard>('dashboard', parseDashboard, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    currentSeason: null,
    announcements: [],
    lastChampion: null,
  }));

export const useHallOfFame = () =>
  usePublishedFile<PublicHallOfFame>('hallOfFame', parseHallOfFame, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    rankingMinimumMatches: 0,
    rankings: [],
    podiums: [],
    revoked: [],
  }));

export const useRivalries = () =>
  usePublishedFile<PublicRivalries>('rivalries', parseRivalries, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    minimumMatches: 0,
    dominancePercent: 70,
    rivalries: [],
  }));

/** Public display names (participants.json); unknown ids show a neutral label. */
export function useNames() {
  const participants = useParticipants();
  const names = new Map((participants.data?.participants ?? []).map((p) => [p.id, p.displayName]));
  return (id: string) => names.get(id) ?? 'Jogador';
}

/** The season the manifest marks as current (registration, draw or in progress). */
export function useCurrentSeason() {
  const manifest = useManifest();
  const seasons = useSeasons();
  const current = seasons.data?.seasons.find((s) => s.id === manifest.data?.currentSeason) ?? null;
  return { manifest, seasons, current };
}

/**
 * Photo + club crest for every list (requested on 30/11/2026). Inside a championship, the club of that season
 * (seasons.json entrants) wins over the player's current club (participants.json).
 */
export function usePeople(seasonId?: string | null): PersonOf {
  const participants = useParticipants();
  const seasons = useSeasons();
  const byId = new Map((participants.data?.participants ?? []).map((p) => [p.id, p]));
  const entrants = new Map(
    (seasons.data?.seasons.find((s) => s.id === seasonId)?.divisions ?? [])
      .flatMap((d) => d.entrants)
      .map((e) => [e.participantId, e]),
  );
  return (id: string): Person => {
    const p = byId.get(id);
    const e = entrants.get(id);
    return {
      name: p?.displayName ?? e?.displayName ?? unknownPerson.name,
      photoUrl: imageUrl(p?.photoPath ?? null),
      club: e?.club ?? p?.club?.name ?? null,
      crestUrl: imageUrl(e ? e.crestPath : (p?.club?.crestPath ?? null)),
    };
  };
}

/** Season shown on Jogos/Tabelas: the current one, otherwise the most recent published. */
export function useShownSeason() {
  const { manifest, seasons, current } = useCurrentSeason();
  return { manifest, seasons, season: current ?? seasons.data?.seasons[0] ?? null };
}

export const useRegulations = () =>
  usePublishedFile<PublicRegulations>('regulations', parseRegulations, (generatedAt) => ({
    schemaVersion: 1,
    generatedAt,
    regulations: [],
  }));
