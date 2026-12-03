import { inviteClaimsSchema, type InviteClaims } from '@griffy/contracts';

const encoder = new TextEncoder();
const decoder = new TextDecoder();

export function base64UrlDecode(text: string): Uint8Array<ArrayBuffer> | null {
  if (!/^[A-Za-z0-9_-]*$/.test(text)) return null;
  const padded = text.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - (text.length % 4)) % 4);
  try {
    const binary = atob(padded);
    const bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
    return bytes;
  } catch {
    return null;
  }
}

/** Standard base64 (keys in INVITE_KEYS). Padding is trimmed with a linear scan (no backtracking regex). */
export function base64Decode(text: string): Uint8Array<ArrayBuffer> | null {
  let end = text.length;
  while (end > 0 && text.charCodeAt(end - 1) === 61 /* '=' */) end--;
  if (text.length - end > 2) return null;
  return base64UrlDecode(text.slice(0, end).replace(/\+/g, '-').replace(/\//g, '_'));
}

const toHex = (bytes: ArrayBuffer) =>
  [...new Uint8Array(bytes)].map((b) => b.toString(16).padStart(2, '0')).join('');

async function hmacKey(raw: Uint8Array<ArrayBuffer>, usage: 'sign' | 'verify') {
  return crypto.subtle.importKey('raw', raw, { name: 'HMAC', hash: 'SHA-256' }, false, [usage]);
}

/** Constant-time comparison of two secrets (compares their SHA-256 digests byte by byte). */
export async function sameSecret(a: string, b: string): Promise<boolean> {
  const [x, y] = await Promise.all([
    crypto.subtle.digest('SHA-256', encoder.encode(a)),
    crypto.subtle.digest('SHA-256', encoder.encode(b)),
  ]);
  const left = new Uint8Array(x);
  const right = new Uint8Array(y);
  let diff = a.length === 0 || b.length === 0 ? 1 : 0;
  for (let i = 0; i < left.length; i++) diff |= (left[i] ?? 0) ^ (right[i] ?? 0);
  return diff === 0;
}

/** Salted daily HMAC of the client address: enough to see abuse, never the IP itself. */
export async function clientTag(ip: string, salt: string, now: number): Promise<string> {
  const day = new Date(now).toISOString().slice(0, 10);
  const key = await hmacKey(encoder.encode(salt), 'sign');
  const mac = await crypto.subtle.sign('HMAC', key, encoder.encode(`${day}|${ip}`));
  return toHex(mac).slice(0, 16);
}

function parseKeys(json: string): Record<string, string> {
  try {
    const value: unknown = JSON.parse(json);
    return value && typeof value === 'object' ? (value as Record<string, string>) : {};
  } catch {
    return {};
  }
}

function base64Url(bytes: Uint8Array): string {
  let text = btoa(String.fromCharCode(...bytes));
  while (text.endsWith('=')) text = text.slice(0, -1);
  return text.replace(/\+/g, '-').replace(/\//g, '_');
}

/**
 * Signs claims in the fixed order of the local API (InviteSigner). Used only for the players link a captain
 * creates; the key id is the one of the captain invite, so both sides keep one rotation scheme.
 */
export async function signInvite(claims: InviteClaims, keysJson: string): Promise<string | null> {
  const keys = parseKeys(keysJson);
  const keyText = Object.hasOwn(keys, claims.kid) ? keys[claims.kid] : undefined;
  const keyBytes = keyText ? base64Decode(keyText) : null;
  if (!keyBytes || keyBytes.length < 32) return null;
  const ordered = {
    kid: claims.kid,
    inv: claims.inv,
    kind: claims.kind,
    season: claims.season,
    team: claims.team,
    exp: claims.exp,
  };
  const payload = base64Url(encoder.encode(JSON.stringify(ordered)));
  const mac = await crypto.subtle.sign(
    'HMAC',
    await hmacKey(keyBytes, 'sign'),
    encoder.encode(`v1.${payload}`),
  );
  return `v1.${payload}.${base64Url(new Uint8Array(mac))}`;
}

/**
 * Verifies a `v1.<claims>.<signature>` invite (HMAC-SHA256 over `v1.<claims>`, Web Crypto verify is constant time).
 * Returns the claims only when the signature, the key id, the schema and the expiry are all valid.
 */
export async function verifyInvite(
  token: string,
  keysJson: string,
  now: number,
): Promise<InviteClaims | null> {
  const parts = token.split('.');
  if (parts.length !== 3 || parts[0] !== 'v1' || token.length > 1024) return null;
  const [, claimsPart = '', signaturePart = ''] = parts;
  const claimsBytes = base64UrlDecode(claimsPart);
  const signature = base64UrlDecode(signaturePart);
  if (!claimsBytes || !signature || signature.length !== 32) return null;

  let raw: unknown;
  try {
    raw = JSON.parse(decoder.decode(claimsBytes));
  } catch {
    return null;
  }
  const kid = raw && typeof raw === 'object' && 'kid' in raw ? (raw as { kid: unknown }).kid : null;
  if (typeof kid !== 'string') return null;
  const keys = parseKeys(keysJson);
  const keyText = Object.hasOwn(keys, kid) ? keys[kid] : undefined;
  const keyBytes = keyText ? base64Decode(keyText) : null;
  if (!keyBytes || keyBytes.length < 32) return null;

  const valid = await crypto.subtle.verify(
    'HMAC',
    await hmacKey(keyBytes, 'verify'),
    signature,
    encoder.encode(`v1.${claimsPart}`),
  );
  if (!valid) return null;

  const claims = inviteClaimsSchema.safeParse(raw);
  if (!claims.success || claims.data.exp * 1000 <= now) return null;
  return claims.data;
}
