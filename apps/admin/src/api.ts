import { errorMessages, isErrorCode, supportHint, type ErrorCode, type FeatureFlag } from '@griffy/contracts';

/**
 * Client for the local API (127.0.0.1 only). The local token is pasted once in Configurações and kept in
 * this origin's localStorage: other websites cannot read it, and the custom header forces a CORS preflight
 * that the API only accepts from the admin origin (ADR-005).
 *
 * Errors follow the shared response model: friendly message + guidance + reference code
 * (details stay in the API log under the same reference).
 */
const apiUrl = (import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:5080';
const configuredDataUrl = (import.meta.env.VITE_PUBLIC_DATA_URL as string | undefined) ?? '/data';
/** Where uploaded images are: decided by the API at startup (a development API writes to the local folder). */
let dataUrl = configuredDataUrl;
const tokenKey = 'griffy.localToken';

export const TOKEN_HEADER = 'X-Griffy-Token';
export const PUBLICATION_FAILED_EVENT = 'griffy:publication-failed';

/** Checks of the background publication after a save (ms): it usually finishes within a couple of seconds. */
const PUBLICATION_CHECKS_MS = [3_000, 10_000, 25_000];
let publicationWatch = 0;

/** The save already answered; the API publishes in the background. Only a failure is shown to the organizer. */
function watchPublication(): void {
  const watch = ++publicationWatch;
  for (const delay of PUBLICATION_CHECKS_MS) {
    window.setTimeout(() => {
      if (watch !== publicationWatch) return; // a newer save restarted the checks
      void fetch(`${apiUrl}/api/publication/status`, {
        headers: { [TOKEN_HEADER]: getLocalToken() ?? '' },
        credentials: 'omit',
      })
        .then((r) => (r.ok ? (r.json() as Promise<{ state: string }>) : null))
        .then((status) => {
          if (status?.state === 'failed' && watch === publicationWatch) {
            publicationWatch++;
            window.dispatchEvent(new Event(PUBLICATION_FAILED_EVENT));
          }
        })
        .catch(() => undefined);
    }, delay);
  }
}

/**
 * Asks the API where it publishes (Local folder or R2) before the first render. A development API with an
 * .env.local pointing at the production bucket would otherwise show broken photos and crests.
 */
export async function detectDataUrl(): Promise<void> {
  try {
    const response = await fetch(`${apiUrl}/api/health`, {
      headers: { [TOKEN_HEADER]: getLocalToken() ?? '' },
      credentials: 'omit',
      signal: AbortSignal.timeout(2_000),
    });
    if (!response.ok) return;
    const health = (await response.json()) as { publishing?: string; features?: Record<string, boolean> };
    dataUrl = health.publishing === 'Local' ? '/data' : configuredDataUrl;
    features = health.features ?? {};
  } catch {
    // API off: keep the configured address; the screens already explain the API is unreachable.
  }
}

/** ADR-010 feature flags reported by the API at startup (all off when the API is unreachable). */
let features: Record<string, boolean> = {};

export function isFeatureOn(flag: FeatureFlag): boolean {
  return features[flag] === true;
}

/** URL of a published image (local folder in development, R2 in production). */
export function publicDataUrl(path: string | null | undefined): string | null {
  return path ? `${dataUrl}/${path}` : null;
}

/** Token detected automatically in development (read by the dev server from user-secrets; never in builds). */
const devToken = (import.meta.env.VITE_LOCAL_TOKEN as string | undefined) || null;

export function isTokenAutomatic(): boolean {
  return devToken !== null;
}

/** Development: always the automatic token (survives rotations). Otherwise: the one pasted in Configurações. */
export function getLocalToken(): string | null {
  return devToken ?? localStorage.getItem(tokenKey);
}

export function setLocalToken(token: string): void {
  const value = token.trim();
  if (value === '') localStorage.removeItem(tokenKey);
  else localStorage.setItem(tokenKey, value);
}

interface Problem {
  title?: string;
  detail?: string;
  code?: string;
  reference?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly code: ErrorCode;
  readonly detail: string | undefined;
  readonly reference: string | undefined;
  readonly fieldErrors: Record<string, string[]>;

  constructor(
    readonly status: number,
    problem: Problem & { code: ErrorCode },
  ) {
    super(problem.title ?? errorMessages[problem.code]);
    this.code = problem.code;
    this.detail = problem.detail;
    this.reference = problem.reference;
    this.fieldErrors = problem.errors ?? {};
  }

  /** Validation problems are fixed by the user; everything else gets the "contact support" guidance. */
  get guidance(): string {
    if (this.code === 'validation_failed') return this.detail ?? 'Revise os campos destacados.';
    if (this.code === 'unauthorized' || this.code === 'network_error') return this.detail ?? '';
    return [this.detail, supportHint(this.reference)].filter(Boolean).join(' ');
  }

  /** First error for a field, accepting both "name" and nested keys like "identities[0].value". */
  field(name: string): string | undefined {
    return this.fieldErrors[name]?.[0];
  }
}

export function fieldError(error: unknown, field: string): string | undefined {
  return error instanceof ApiError ? error.field(field) : undefined;
}

async function readProblem(response: Response): Promise<Problem> {
  try {
    return (await response.json()) as Problem;
  } catch {
    return {};
  }
}

/** Sends an authenticated request and maps failures to the shared response model. */
async function send(path: string, init: RequestInit & { json?: unknown } = {}): Promise<Response> {
  const token = getLocalToken();
  if (!token) {
    throw new ApiError(401, {
      code: 'unauthorized',
      title: 'Token local não configurado.',
      detail: 'Abra Configurações e cole o token gerado por tools/setup-local.ps1.',
    });
  }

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
    throw new ApiError(0, {
      code: 'network_error',
      title: errorMessages.network_error,
      detail: 'Rode: dotnet run --project src/Griffy.Api --launch-profile Development',
    });
  }

  const publication = response.headers.get('X-Griffy-Publication');
  if (publication === 'failed') {
    window.dispatchEvent(new Event(PUBLICATION_FAILED_EVENT));
  } else if (publication === 'queued') {
    watchPublication();
  }

  if (!response.ok) {
    const problem = await readProblem(response);
    const code: ErrorCode = isErrorCode(problem.code)
      ? problem.code
      : response.status === 401
        ? 'unauthorized'
        : response.status >= 500
          ? 'unexpected_error'
          : 'bad_request';
    throw new ApiError(response.status, { ...problem, code });
  }

  return response;
}

export async function apiFetch<T>(path: string, init: RequestInit & { json?: unknown } = {}): Promise<T> {
  const response = await send(path, init);
  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

/** Private binary resource (e.g. evidence photo) as an object URL; the caller revokes it. */
export async function apiObjectUrl(path: string): Promise<string> {
  const response = await send(path);
  return URL.createObjectURL(await response.blob());
}

export function uploadFile<T>(path: string, file: File): Promise<T> {
  const form = new FormData();
  form.append('file', file);
  return apiFetch<T>(path, { method: 'POST', body: form });
}
