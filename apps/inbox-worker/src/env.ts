/**
 * Bindings and secrets of the inbox Worker (ADR-007). The storage interfaces are the subset of the Cloudflare
 * runtime types this Worker uses, so the code has no runtime dependency besides the contracts package.
 */
export interface D1Result<T> {
  results: T[];
}

export interface D1PreparedStatement {
  bind(...values: (string | number | null)[]): D1PreparedStatement;
  first<T>(): Promise<T | null>;
  all<T>(): Promise<D1Result<T>>;
  run(): Promise<unknown>;
}

export interface D1Database {
  prepare(sql: string): D1PreparedStatement;
  batch(statements: D1PreparedStatement[]): Promise<unknown[]>;
}

export interface R2Object {
  arrayBuffer(): Promise<ArrayBuffer>;
  httpMetadata?: { contentType?: string };
}

export interface R2Bucket {
  put(
    key: string,
    value: ArrayBuffer,
    options?: { httpMetadata?: { contentType?: string } },
  ): Promise<unknown>;
  get(key: string): Promise<R2Object | null>;
  delete(keys: string | string[]): Promise<void>;
}

export interface RateLimit {
  limit(options: { key: string }): Promise<{ success: boolean }>;
}

export interface Env {
  DB: D1Database;
  QUARANTINE: R2Bucket;
  /** Workers rate limiting binding (10 per minute per IP). */
  IP_LIMITER: RateLimit;
  /** Secret: JSON object `{ "<kid>": "<base64 key of 32 bytes>" }` shared with the local API (user-secrets). */
  INVITE_KEYS: string;
  /** Secret: token the local admin uses to pull the queue (256 bits). */
  PULL_TOKEN: string;
  /** Secret: Turnstile secret key. */
  TURNSTILE_SECRET: string;
  /** Secret: salt for the daily HMAC of the client IP in the usage log. */
  LOG_SALT: string;
  /** Public site origin (CORS) and the hostname Turnstile must report. */
  ALLOWED_ORIGIN: string;
  TURNSTILE_HOSTNAME: string;
}

export interface TurnstileOutcome {
  success: boolean;
  hostname?: string;
  action?: string;
}

/** Side effects injected so the security rules are testable without the network. */
export interface Deps {
  verifyTurnstile(token: string, ip: string, env: Env): Promise<TurnstileOutcome>;
  now(): number;
  newId(): string;
}
