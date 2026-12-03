/**
 * Security headers for the public site (Cloudflare Pages `_headers` file), D10.
 * Generated at build time so the CSP can allow exactly one extra origin: the R2 public data origin.
 */
export interface SecurityHeadersOptions {
  /** Origin of the published JSON/images (R2 public bucket). Undefined = same origin only. */
  dataOrigin?: string | undefined;
  /**
   * MVP 2 (ADR-007): origin of the inbox Worker (public write). When set, the CSP also allows Cloudflare Turnstile
   * (script and frame) for the invite page. Undefined = no public write: nothing extra is allowed.
   */
  inboxOrigin?: string | undefined;
  /** Preview build (branch mvp2, staging data): search engines must not index it. */
  preview?: boolean | undefined;
}

export const TURNSTILE_ORIGIN = 'https://challenges.cloudflare.com';

function normalizeOrigin(name: string, value: string | undefined): string | undefined {
  if (value === undefined || value.trim() === '') return undefined;
  const url = new URL(value);
  if (url.protocol !== 'https:') {
    throw new Error(`${name} must use https: ${value}`);
  }
  return url.origin;
}

export function normalizeDataOrigin(value: string | undefined): string | undefined {
  return normalizeOrigin('PUBLIC_DATA_ORIGIN', value);
}

export function normalizeInboxOrigin(value: string | undefined): string | undefined {
  return normalizeOrigin('PUBLIC_INBOX_ORIGIN', value);
}

export function buildContentSecurityPolicy({ dataOrigin, inboxOrigin }: SecurityHeadersOptions = {}): string {
  const data = dataOrigin ? ` ${dataOrigin}` : '';
  const inbox = inboxOrigin ? ` ${inboxOrigin}` : '';
  const turnstile = inboxOrigin ? ` ${TURNSTILE_ORIGIN}` : '';
  return [
    "default-src 'none'",
    `script-src 'self'${turnstile}`,
    "style-src 'self'",
    `img-src 'self' data:${data}`,
    "font-src 'self'",
    `connect-src 'self'${data}${inbox}`,
    ...(inboxOrigin ? [`frame-src ${TURNSTILE_ORIGIN}`] : []),
    "manifest-src 'self'",
    "base-uri 'none'",
    "form-action 'none'",
    "frame-ancestors 'none'",
    "object-src 'none'",
    'upgrade-insecure-requests',
  ].join('; ');
}

export function buildHeadersFile(options: SecurityHeadersOptions = {}): string {
  const headers: Record<string, string> = {
    'Content-Security-Policy': buildContentSecurityPolicy(options),
    'Strict-Transport-Security': 'max-age=63072000; includeSubDomains',
    'X-Content-Type-Options': 'nosniff',
    'X-Frame-Options': 'DENY',
    'Referrer-Policy': 'strict-origin-when-cross-origin',
    'Permissions-Policy':
      'accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()',
    'Cross-Origin-Opener-Policy': 'same-origin',
    'Cross-Origin-Resource-Policy': 'same-origin',
  };
  if (options.preview) headers['X-Robots-Tag'] = 'noindex, nofollow';

  const lines = ['/*', ...Object.entries(headers).map(([name, value]) => `  ${name}: ${value}`)];
  // Hashed build assets can be cached forever; HTML must always be revalidated.
  lines.push('', '/assets/*', '  Cache-Control: public, max-age=31536000, immutable');
  lines.push('', '/index.html', '  Cache-Control: no-cache');
  return `${lines.join('\n')}\n`;
}
