/**
 * Client for the local API (127.0.0.1 only). The local token is pasted once in Configurações and kept in
 * this origin's localStorage: other websites cannot read it, and the custom header forces a CORS preflight
 * that the API only accepts from the admin origin.
 */
const apiUrl = (import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:5080';
const tokenKey = 'griffy.localToken';

export const TOKEN_HEADER = 'X-Griffy-Token';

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
  ) {
    super(message);
  }
}

export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = getLocalToken();
  if (!token) throw new ApiError(401, 'Token local não configurado. Abra Configurações.');

  const headers = new Headers(init.headers);
  headers.set(TOKEN_HEADER, token);
  if (init.body !== undefined) headers.set('Content-Type', 'application/json');

  let response: Response;
  try {
    response = await fetch(`${apiUrl}${path}`, { ...init, headers, credentials: 'omit' });
  } catch {
    throw new ApiError(0, 'API local indisponível. Rode: dotnet run --project src/Griffy.Api');
  }

  if (response.status === 401) throw new ApiError(401, 'Token local inválido. Confira em Configurações.');
  if (!response.ok) throw new ApiError(response.status, `Erro da API (${response.status}).`);
  return (await response.json()) as T;
}
