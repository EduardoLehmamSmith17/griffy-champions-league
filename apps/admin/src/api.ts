/**
 * Client for the local API (127.0.0.1 only). The local token is pasted once in Configurações and kept in
 * this origin's localStorage: other websites cannot read it, and the custom header forces a CORS preflight
 * that the API only accepts from the admin origin (ADR-005).
 */
const apiUrl = (import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:5080';
const dataUrl = (import.meta.env.VITE_PUBLIC_DATA_URL as string | undefined) ?? '/data';
const tokenKey = 'griffy.localToken';

export const TOKEN_HEADER = 'X-Griffy-Token';
export const PUBLICATION_FAILED_EVENT = 'griffy:publication-failed';

/** URL of a published image (local folder in development, R2 in production). */
export function publicDataUrl(path: string | null | undefined): string | null {
  return path ? `${dataUrl}/${path}` : null;
}

export function getLocalToken(): string | null {
  return localStorage.getItem(tokenKey);
}

export function setLocalToken(token: string): void {
  const value = token.trim();
  if (value === '') localStorage.removeItem(tokenKey);
  else localStorage.setItem(tokenKey, value);
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly fieldErrors: Record<string, string[]> = {},
    readonly body?: unknown,
  ) {
    super(message);
  }

  /** First error for a field, accepting both "name" and nested keys like "identities[0].value". */
  field(name: string): string | undefined {
    return this.fieldErrors[name]?.[0];
  }
}

async function readProblem(
  response: Response,
): Promise<{ title?: string; errors?: Record<string, string[]>; body?: unknown }> {
  try {
    const body = (await response.json()) as { title?: string; errors?: Record<string, string[]> };
    return { ...body, body };
  } catch {
    return {};
  }
}

export async function apiFetch<T>(path: string, init: RequestInit & { json?: unknown } = {}): Promise<T> {
  const token = getLocalToken();
  if (!token) throw new ApiError(401, 'Token local não configurado. Abra Configurações.');

  const { json, ...rest } = init;
  const headers = new Headers(rest.headers);
  headers.set(TOKEN_HEADER, token);
  let body = rest.body;
  if (json !== undefined) {
    headers.set('Content-Type', 'application/json');
    body = JSON.stringify(json);
  }

  let response: Response;
  try {
    response = await fetch(`${apiUrl}${path}`, { ...rest, body: body ?? null, headers, credentials: 'omit' });
  } catch {
    throw new ApiError(0, 'API local indisponível. Rode: dotnet run --project src/Griffy.Api');
  }

  if (response.headers.get('X-Griffy-Publication') === 'failed') {
    window.dispatchEvent(new Event(PUBLICATION_FAILED_EVENT));
  }

  if (response.status === 401) throw new ApiError(401, 'Token local inválido. Confira em Configurações.');
  if (!response.ok) {
    const problem = await readProblem(response);
    throw new ApiError(
      response.status,
      problem.title ?? `Erro da API (${response.status}).`,
      problem.errors ?? {},
      problem.body,
    );
  }

  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

export function uploadFile<T>(path: string, file: File): Promise<T> {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<T>(path, { method: 'POST', body: form });
}

export function fieldError(error: unknown, field: string): string | undefined {
  return error instanceof ApiError ? error.field(field) : undefined;
}
