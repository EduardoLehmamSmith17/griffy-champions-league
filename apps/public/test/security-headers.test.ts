import { existsSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { buildContentSecurityPolicy, buildHeadersFile, normalizeDataOrigin } from '../security-headers';

describe('public site security headers (D10)', () => {
  const file = buildHeadersFile({ dataOrigin: 'https://data.example.com' });

  it.each([
    'Content-Security-Policy',
    'Strict-Transport-Security',
    'X-Content-Type-Options: nosniff',
    'X-Frame-Options: DENY',
    'Referrer-Policy',
    'Permissions-Policy',
  ])('includes %s for every path', (header) => {
    const globalBlock = file.split('\n\n')[0] ?? '';
    expect(globalBlock.startsWith('/*')).toBe(true);
    expect(globalBlock).toContain(header);
  });

  it('CSP forbids inline scripts, eval, framing and foreign origins', () => {
    const csp = buildContentSecurityPolicy({ dataOrigin: 'https://data.example.com' });
    expect(csp).toContain("default-src 'none'");
    expect(csp).toContain("script-src 'self'");
    expect(csp).not.toContain('unsafe-inline');
    expect(csp).not.toContain('unsafe-eval');
    expect(csp).toContain("frame-ancestors 'none'");
    expect(csp).toContain("connect-src 'self' https://data.example.com");
  });

  it('only accepts an https data origin and strips paths', () => {
    expect(normalizeDataOrigin('https://data.example.com/some/path')).toBe('https://data.example.com');
    expect(normalizeDataOrigin(undefined)).toBeUndefined();
    expect(() => normalizeDataOrigin('http://data.example.com')).toThrow();
    expect(() => normalizeDataOrigin("https://x.com; script-src 'unsafe-inline'")).toThrow();
  });

  it('only the preview build (staging) asks search engines not to index', () => {
    expect(file).not.toContain('X-Robots-Tag');
    const preview = buildHeadersFile({ dataOrigin: 'https://data.example.com', preview: true });
    expect(preview.split('\n\n')[0]).toContain('X-Robots-Tag: noindex, nofollow');
  });

  it('production build ships the _headers file', () => {
    const built = new URL('../dist/_headers', import.meta.url);
    if (!existsSync(built)) return; // unit run before build; CI runs tests after build too
    expect(readFileSync(built, 'utf8')).toContain('Content-Security-Policy');
  });
});
