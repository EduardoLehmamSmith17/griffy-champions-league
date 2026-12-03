import type { PublicEvent, PublicMatch, PublicSeason } from '@griffy/contracts';

/**
 * MVP 3 E5 (D25): pure helpers of the public event pages (hub, event, live now, agenda, "follow"). Everything is
 * derived from the published files; nothing here is stored or sent anywhere.
 */

export type EventStatus = 'registration' | 'live' | 'finished';

export const eventStatusLabels: Record<EventStatus, string> = {
  registration: 'Inscrições',
  live: 'Em andamento',
  finished: 'Encerrado',
};

/** Live when some competition is in progress, then registration (or draw), otherwise finished. */
export function eventStatus(seasons: readonly Pick<PublicSeason, 'status'>[]): EventStatus {
  if (seasons.some((s) => s.status === 'InProgress')) return 'live';
  if (seasons.some((s) => s.status === 'Registration' || s.status === 'Draw')) return 'registration';
  return 'finished';
}

/** Calendar day in São Paulo (YYYY-MM-DD), the time zone of every published kick-off (D16). */
const dayFormatter = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
});
export const saoPauloDay = (date: Date) => dayFormatter.format(date);

/** Day of a match: its kick-off when set, otherwise its deadline (null when it has neither). */
export function matchDay(match: Pick<PublicMatch, 'scheduledAt' | 'deadline'>): string | null {
  if (match.scheduledAt) return saoPauloDay(new Date(match.scheduledAt));
  return match.deadline ?? null;
}

/** Sort key: dated matches first by date and time, then by round. */
function sortKey(match: PublicMatch): string {
  const when = match.scheduledAt ?? (match.deadline ? `${match.deadline}T23:59` : '9999');
  return `${when}|${String(match.round).padStart(3, '0')}|${String(match.leg)}`;
}

export const byDate = (a: PublicMatch, b: PublicMatch) => sortKey(a).localeCompare(sortKey(b));

/** First and last day of an event's matches (null before the fixtures). */
export function eventPeriod(matches: readonly PublicMatch[]): { from: string; to: string } | null {
  const days = matches
    .map(matchDay)
    .filter((d): d is string => d !== null)
    .sort();
  const from = days[0];
  const to = days[days.length - 1];
  return from && to ? { from, to } : null;
}

export const isPlayed = (m: PublicMatch) => m.state !== 'Scheduled';

/** Unified agenda: matches still to play (by date) and the latest results (most recent first). */
export function agenda(matches: readonly PublicMatch[], limit = 20) {
  const upcoming = matches
    .filter((m) => m.state === 'Scheduled')
    .sort(byDate)
    .slice(0, limit);
  const recent = matches
    .filter((m) => isPlayed(m) && m.state !== 'Voided')
    .sort((a, b) => byDate(b, a))
    .slice(0, limit);
  return { upcoming, recent };
}

/** Matches of the day in São Paulo (any state), for "Ao vivo agora". */
export function matchesOfDay(matches: readonly PublicMatch[], now: Date): PublicMatch[] {
  const today = saoPauloDay(now);
  return matches.filter((m) => m.scheduledAt && saoPauloDay(new Date(m.scheduledAt)) === today).sort(byDate);
}

export const involves = (m: Pick<PublicMatch, 'homeId' | 'awayId'>, id: string) =>
  m.homeId === id || m.awayId === id;

export const opponentOf = (m: Pick<PublicMatch, 'homeId' | 'awayId'>, id: string) =>
  m.homeId === id ? m.awayId : m.homeId;

/** Next match still to play of a competitor, across every competition. */
export function nextMatchOf(matches: readonly PublicMatch[], id: string): PublicMatch | null {
  return matches.filter((m) => m.state === 'Scheduled' && involves(m, id)).sort(byDate)[0] ?? null;
}

/** Competitions a competitor is registered in, active ones first. */
export function competitionsOf(seasons: readonly PublicSeason[], id: string): PublicSeason[] {
  const order = { InProgress: 0, Draw: 1, Registration: 2, Finished: 3, Archived: 4 } as const;
  return seasons
    .filter((s) => s.divisions.some((d) => d.entrants.some((e) => e.participantId === id)))
    .sort((a, b) => (order[a.status] ?? 9) - (order[b.status] ?? 9));
}

const activeStatuses = new Set(['Registration', 'Draw', 'InProgress']);
export const isActive = (s: Pick<PublicSeason, 'status'>) => activeStatuses.has(s.status);

/** Label of a competition inside its event: Série A/B…, Final, Chave/Principal. */
export function roleLabel(competition: PublicEvent['competitions'][number]): string {
  if (competition.role === 'Division') return `Série ${String.fromCharCode(64 + (competition.level ?? 1))}`;
  if (competition.role === 'Final') return 'Final';
  if (competition.role === 'Parallel') return 'Chave paralela';
  return 'Principal';
}

/** Competitions in reading order: series by level, parallels, main, final last. */
export function orderedCompetitions(event: PublicEvent) {
  const rank = (c: PublicEvent['competitions'][number]) =>
    c.role === 'Division' ? (c.level ?? 1) : c.role === 'Final' ? 1000 : 500;
  return [...event.competitions].sort((a, b) => rank(a) - rank(b));
}

/** The event a championship belongs to (each championship is in exactly one event, ADR-008). */
export function eventOf(events: readonly PublicEvent[], seasonId: string): PublicEvent | null {
  return events.find((e) => e.competitions.some((c) => c.seasonId === seasonId)) ?? null;
}

const kickOff = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  weekday: 'short',
  day: '2-digit',
  month: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});
const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

export function whenLabel(match: PublicMatch): string {
  if (match.scheduledAt) return kickOff.format(new Date(match.scheduledAt));
  if (match.deadline) return `até ${dateOnly(match.deadline)}`;
  return `Rodada ${String(match.round)}`;
}
