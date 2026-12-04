import type { Match, Season } from './types';

/** Dates and times of the league are always shown in São Paulo time (D16). */
const parts = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'America/Sao_Paulo',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});
const shortTime = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});
export const hourOnly = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  hour: '2-digit',
  minute: '2-digit',
});

/** "YYYY-MM-DDTHH:mm" in São Paulo (value of a datetime-local input). */
export function toLocalInput(iso: string | null): string {
  if (!iso) return '';
  const p = Object.fromEntries(parts.formatToParts(new Date(iso)).map((x) => [x.type, x.value]));
  return `${p.year ?? ''}-${p.month ?? ''}-${p.day ?? ''}T${p.hour ?? ''}:${p.minute ?? ''}`;
}

export const formatKickOff = (iso: string) => shortTime.format(new Date(iso));

/** D17: ready message for WhatsApp (wa.me link, no paid API); the organizer picks the group or person. */
export function whatsAppLink(season: Season, match: Match): string {
  const when = match.scheduledAt
    ? `${formatKickOff(match.scheduledAt)} (horário de Brasília). Tolerância de ${String(season.schedule.toleranceMinutes)} min; depois disso a partida pode virar WO.`
    : match.deadline
      ? `prazo até ${new Date(`${match.deadline}T12:00:00`).toLocaleDateString('pt-BR')}.`
      : 'horário a combinar.';
  const text = `${season.name} · ${season.edition}\n${match.home.name} x ${match.away.name} — ${match.roundName ?? `rodada ${String(match.round)}`}\n${when}`;
  return `https://wa.me/?text=${encodeURIComponent(text)}`;
}

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});

export function formatDateTime(iso: string): string {
  return dateTime.format(new Date(iso));
}
