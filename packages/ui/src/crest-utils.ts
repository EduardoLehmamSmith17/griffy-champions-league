const HEX = /^#[0-9A-Fa-f]{6}$/;

/** Colors come from organizer data: anything that is not a strict #RRGGBB falls back to the theme. */
export function safeColor(value: string | null | undefined, fallback: string): string {
  return value && HEX.test(value) ? value : fallback;
}

export function initials(name: string, max = 3): string {
  const words = name.trim().split(/\s+/).filter(Boolean);
  const letters = words.length > 1 ? words.map((w) => w[0] ?? '') : [...(words[0] ?? '')];
  return letters.join('').slice(0, max).toUpperCase() || '?';
}
