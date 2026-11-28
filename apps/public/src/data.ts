import { useQuery } from '@tanstack/react-query';
import {
  parseManifest,
  parseParticipants,
  parseSeasons,
  parseTransparency,
  type PublicManifest,
  type PublicParticipants,
  type PublicSeasons,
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

async function fetchJson(key: string, signal?: AbortSignal): Promise<unknown> {
  const response = await fetch(`${dataUrl}/${key}`, {
    signal: signal ?? null,
    cache: 'no-cache',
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

export function useManifest() {
  return useQuery({ queryKey: ['manifest'], queryFn: ({ signal }) => fetchManifest(signal), retry });
}

/** Files are only read when the manifest lists them, with the manifest's version hash as cache key. */
export function useParticipants() {
  const manifest = useManifest();
  const file = manifest.data?.files.participants;
  return useQuery<PublicParticipants>({
    queryKey: ['participants', file?.sha256],
    enabled: manifest.isSuccess,
    queryFn: async ({ signal }) => {
      if (!file) return { schemaVersion: 1, generatedAt: manifest.data?.generatedAt ?? '', participants: [] };
      return parseParticipants(await fetchJson(file.path, signal));
    },
    retry,
  });
}

export function useSeasons() {
  const manifest = useManifest();
  const file = manifest.data?.files.seasons;
  return useQuery<PublicSeasons>({
    queryKey: ['seasons', file?.sha256],
    enabled: manifest.isSuccess,
    queryFn: async ({ signal }) => {
      if (!file) return { schemaVersion: 1, generatedAt: manifest.data?.generatedAt ?? '', seasons: [] };
      return parseSeasons(await fetchJson(file.path, signal));
    },
    retry,
  });
}

/** The season the manifest marks as current (registration, draw or in progress). */
export function useCurrentSeason() {
  const manifest = useManifest();
  const seasons = useSeasons();
  const current = seasons.data?.seasons.find((s) => s.id === manifest.data?.currentSeason) ?? null;
  return { manifest, seasons, current };
}

export function useTransparency() {
  const manifest = useManifest();
  const file = manifest.data?.files.transparency;
  return useQuery<PublicTransparency>({
    queryKey: ['transparency', file?.sha256],
    enabled: manifest.isSuccess,
    queryFn: async ({ signal }) => {
      if (!file) return { schemaVersion: 1, generatedAt: manifest.data?.generatedAt ?? '', draws: [] };
      return parseTransparency(await fetchJson(file.path, signal));
    },
    retry,
  });
}
