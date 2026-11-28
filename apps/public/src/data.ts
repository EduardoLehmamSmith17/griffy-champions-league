import { useQuery } from '@tanstack/react-query';
import { parseManifest, type PublicManifest } from '@griffy/contracts';

const dataUrl = import.meta.env.VITE_PUBLIC_DATA_URL as string;

export class DataNotPublishedError extends Error {
  constructor() {
    super('Nenhum dado publicado ainda.');
  }
}

/** Reads the public manifest. Every JSON is validated against the shared contract before use (D10). */
export async function fetchManifest(signal?: AbortSignal): Promise<PublicManifest> {
  const response = await fetch(`${dataUrl}/manifest.json`, {
    signal: signal ?? null,
    cache: 'no-cache',
    credentials: 'omit',
  });
  if (response.status === 404) throw new DataNotPublishedError();
  if (!response.ok) throw new Error(`Falha ao carregar dados públicos (${response.status}).`);
  return parseManifest(await response.json());
}

export function useManifest() {
  return useQuery({
    queryKey: ['manifest'],
    queryFn: ({ signal }) => fetchManifest(signal),
    retry: (count, error) => !(error instanceof DataNotPublishedError) && count < 2,
  });
}
