import { Link } from '@tanstack/react-router';
import { formatScore, matchStateLabels, type PublicMatch, type PublicSeason } from '@griffy/contracts';
import { Badge } from '@griffy/ui';
import { usePeople } from './data';
import { whenLabel } from './event-utils';

/**
 * Compact match line used by the unified agenda, "Ao vivo agora", "meus jogos" and the player's personal page
 * (E5): when, competition, both sides and the score, with links to the match and the competition.
 */
export function AgendaList({
  matches,
  seasons,
  empty,
  label,
}: {
  matches: readonly PublicMatch[];
  seasons: readonly PublicSeason[];
  empty: string;
  label: string;
}) {
  const personOf = usePeople();
  const seasonOf = new Map(seasons.map((s) => [s.id, s]));
  if (matches.length === 0) return <p className="text-sm text-charcoal-400">{empty}</p>;
  return (
    <ul className="flex flex-col divide-y divide-charcoal-800" aria-label={label}>
      {matches.map((m) => {
        const season = seasonOf.get(m.seasonId);
        return (
          <li
            key={m.id}
            className="flex flex-col gap-1 py-2 text-sm sm:flex-row sm:items-center sm:gap-3"
            data-testid="agenda-match"
          >
            <span className="w-36 shrink-0 text-xs text-charcoal-400">{whenLabel(m)}</span>
            <span className="min-w-0 flex-1">
              <Link
                to="/partidas/$matchId"
                params={{ matchId: m.id }}
                className="font-medium hover:text-gold-300"
              >
                {personOf(m.homeId).name}{' '}
                <span className="font-display text-gold-300">
                  {m.state === 'Scheduled' || m.state === 'Voided' ? 'x' : formatScore(m)}
                </span>{' '}
                {personOf(m.awayId).name}
              </Link>
              {season ? (
                <Link
                  to="/campeonatos/$seasonId"
                  params={{ seasonId: season.id }}
                  className="block truncate text-xs text-charcoal-400 hover:text-gold-300"
                >
                  {season.name} · {season.edition}
                </Link>
              ) : null}
            </span>
            {m.state !== 'Scheduled' ? <Badge>{matchStateLabels[m.state]}</Badge> : null}
          </li>
        );
      })}
    </ul>
  );
}
