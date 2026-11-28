/**
 * Shared formatting helpers (admin + public). One implementation, no copies per app.
 * Stars are integers in tenths everywhere (ADR-003): 45 → "4,5".
 */
export function formatStars(tenths: number): string {
  return (tenths / 10).toLocaleString('pt-BR', { minimumFractionDigits: tenths % 10 === 0 ? 0 : 1 });
}

/** Valid star values in tenths, from 5 stars down to half a star. */
export const starOptions: readonly number[] = Array.from({ length: 10 }, (_, i) => 50 - i * 5);

/** Short form of a SHA-256 hex for display (full value stays available for copy/verification). */
export function shortHash(hex: string, length = 16): string {
  return hex.length > length ? `${hex.slice(0, length)}…` : hex;
}
