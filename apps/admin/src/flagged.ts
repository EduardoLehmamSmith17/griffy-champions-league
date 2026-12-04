/**
 * E8: names with words the organizer flagged (offensive). Only a warning (decided on 03/12/2026): nothing is refused.
 * Accents, case, spaces and common swaps (0→o, 1→i, 3→e, 4→a, 5→s, 7→t, @→a, $→s) are ignored, so "P4l@vr40" matches
 * "palavrao".
 */
const swaps: Record<string, string> = {
  '0': 'o',
  '1': 'i',
  '3': 'e',
  '4': 'a',
  '5': 's',
  '7': 't',
  '@': 'a',
  $: 's',
};

export function normalizeName(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/[013457@$]/g, (c) => swaps[c] ?? c)
    .replace(/[^a-z]/g, '');
}

/** The first flagged term found in any of the texts, or null. */
export function flaggedTerm(
  texts: readonly (string | null | undefined)[],
  terms: readonly string[],
): string | null {
  const haystack = texts.filter(Boolean).map((t) => normalizeName(t ?? ''));
  for (const term of terms) {
    const needle = normalizeName(term);
    if (needle.length >= 2 && haystack.some((h) => h.includes(needle))) return term;
  }
  return null;
}
