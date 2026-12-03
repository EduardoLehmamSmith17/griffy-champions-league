import { existsSync, readFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { join } from 'node:path';

/**
 * Development convenience (ADR-005, addendum): the admin dev server reads the local API token from this machine's
 * .NET user-secrets (Development store) and exposes it ONLY to the dev build, so the organizer never pastes it.
 * - Production builds (`vite build`) never receive the token.
 * - The dev server listens on localhost only; Vite blocks cross-origin module requests, so other sites cannot read it.
 * - In development this token wins over one pasted in Configurações (so rotations never break the admin).
 * - `vite --mode staging` (MVP 2, D19) reads the Staging store, so the admin talks to the staging API.
 */
const USER_SECRETS_ID = 'griffy-champions-league-api';
const STAGING_SECRETS_ID = 'griffy-champions-league-api-staging';

export function userSecretsId(mode: string): string {
  return mode === 'staging' ? STAGING_SECRETS_ID : USER_SECRETS_ID;
}

function secretsFile(id: string): string {
  return process.platform === 'win32'
    ? join(
        process.env.APPDATA ?? join(homedir(), 'AppData', 'Roaming'),
        'Microsoft',
        'UserSecrets',
        id,
        'secrets.json',
      )
    : join(homedir(), '.microsoft', 'usersecrets', id, 'secrets.json');
}

export function readLocalToken(mode = 'development'): string {
  const file = secretsFile(userSecretsId(mode));
  if (!existsSync(file)) return '';
  try {
    const text = readFileSync(file, 'utf8');
    // dotnet user-secrets writes a UTF-8 byte order mark; JSON.parse rejects it.
    const secrets = JSON.parse(text.charCodeAt(0) === 0xfeff ? text.slice(1) : text) as Record<
      string,
      unknown
    >;
    const token = secrets['Api:LocalToken'];
    return typeof token === 'string' ? token : '';
  } catch {
    return '';
  }
}

export function localDevToken() {
  return {
    name: 'griffy-local-dev-token',
    config(_config: unknown, env: { command: string; mode: string }) {
      // Exposed through Vite's env mechanism (VITE_ prefix) only when serving; builds never see it.
      if (env.command === 'serve') {
        const token = readLocalToken(env.mode);
        if (token) process.env.VITE_LOCAL_TOKEN = token;
      } else {
        delete process.env.VITE_LOCAL_TOKEN;
      }
    },
  };
}
