import {
  inviteClaimsSchema,
  statusResponseSchema,
  type InviteClaims,
  type MatchResultSubmission,
  type StatusResponse,
  type Submission,
} from '@griffy/contracts';

/**
 * MVP 2 public write (ADR-007): the invite page talks only to the inbox Worker named in the manifest. The token
 * travels in the address fragment (never sent to any server by the browser) and then in the Authorization header.
 * The claims are decoded here only to show the scope; the Worker verifies the signature on every call.
 */
export function decodeInvite(token: string): InviteClaims | null {
  const parts = token.split('.');
  if (parts.length !== 3 || parts[0] !== 'v1' || token.length > 1024) return null;
  const part = parts[1] ?? '';
  if (!/^[A-Za-z0-9_-]+$/.test(part)) return null;
  try {
    let text = part.replace(/-/g, '+').replace(/_/g, '/');
    while (text.length % 4 !== 0) text += '=';
    const binary = atob(text);
    const bytes = Uint8Array.from(binary, (c) => c.charCodeAt(0));
    const claims = inviteClaimsSchema.safeParse(JSON.parse(new TextDecoder().decode(bytes)));
    return claims.success ? claims.data : null;
  } catch {
    return null;
  }
}

/** Token from the address fragment (`/convite#v1.xxx.yyy`). */
export function tokenFromHash(hash: string): string {
  return hash.startsWith('#') ? hash.slice(1) : hash;
}

export type InviteErrorCode =
  'unauthorized' | 'closed' | 'turnstile' | 'rate_limited' | 'too_large' | 'invalid' | 'unavailable';

const messages: Record<InviteErrorCode, string> = {
  unauthorized: 'Link inválido, vencido ou revogado. Peça um novo ao organizador.',
  closed: 'O prazo de inscrição terminou.',
  turnstile: 'Confirme que você não é um robô e tente de novo.',
  rate_limited: 'Muitos envios seguidos. Espere alguns minutos.',
  too_large: 'Arquivo grande demais (máximo 5 MB).',
  invalid: 'Dados inválidos. Revise o formulário.',
  unavailable: 'Serviço indisponível agora. Tente mais tarde.',
};

export class InviteError extends Error {
  constructor(public readonly code: InviteErrorCode) {
    super(messages[code]);
  }
}

async function call(inboxUrl: string, path: string, token: string, init: RequestInit = {}): Promise<unknown> {
  let response: Response;
  try {
    response = await fetch(`${inboxUrl.replace(/\/$/, '')}${path}`, {
      ...init,
      credentials: 'omit',
      cache: 'no-store',
      headers: { ...(init.headers as Record<string, string> | undefined), Authorization: `Invite ${token}` },
    });
  } catch {
    throw new InviteError('unavailable');
  }
  if (response.ok) return response.json();
  let code: InviteErrorCode = 'unavailable';
  try {
    const body = (await response.json()) as { error?: unknown };
    if (typeof body.error === 'string' && Object.hasOwn(messages, body.error))
      code = body.error as InviteErrorCode;
  } catch {
    // keep the generic message
  }
  throw new InviteError(code);
}

export async function fetchStatus(inboxUrl: string, token: string): Promise<StatusResponse> {
  return statusResponseSchema.parse(await call(inboxUrl, '/v1/status', token));
}

type JsonSubmission = Exclude<Submission, { kind: 'TeamCrest' } | { kind: 'MatchResult' }>;

export async function sendSubmission(
  inboxUrl: string,
  token: string,
  turnstileToken: string,
  submission: JsonSubmission,
): Promise<void> {
  await call(inboxUrl, '/v1/submissions', token, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ turnstileToken, submission }),
  });
}

export async function sendUpload(
  inboxUrl: string,
  token: string,
  turnstileToken: string,
  payload: { kind: 'TeamCrest'; seasonId: string; teamId: string } | MatchResultSubmission,
  file: File,
): Promise<void> {
  const form = new FormData();
  form.set('turnstileToken', turnstileToken);
  form.set('payload', JSON.stringify(payload));
  form.set('file', file);
  await call(inboxUrl, '/v1/uploads', token, { method: 'POST', body: form });
}

export async function createPlayerLink(
  inboxUrl: string,
  token: string,
  turnstileToken: string,
  maxUses: number,
): Promise<{ token: string; expiresAt: number }> {
  const body = (await call(inboxUrl, '/v1/player-invites', token, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ turnstileToken, maxUses }),
  })) as { token: string; expiresAt: number };
  return body;
}

/** PNG, JPEG or WebP up to 5 MB (the Worker checks the signature again; the local API re-encodes). */
export const ACCEPTED_IMAGES = 'image/png,image/jpeg,image/webp';
export const MAX_IMAGE_BYTES = 5 * 1024 * 1024;

/** D18: check-in window: from kick-off − checkInMinutes until kick-off + tolerance. */
export function checkInOpen(
  kickOff: Date,
  checkInMinutes: number,
  toleranceMinutes: number,
  now: Date,
): boolean {
  if (checkInMinutes <= 0) return false;
  const start = kickOff.getTime() - checkInMinutes * 60_000;
  const end = kickOff.getTime() + toleranceMinutes * 60_000;
  return now.getTime() >= start && now.getTime() <= end;
}
