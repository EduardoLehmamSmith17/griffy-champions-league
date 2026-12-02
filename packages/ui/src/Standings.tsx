import { Card } from './Card';
import { Hint } from './Hint';
import { PlayerChip } from './Person';
import type { PersonOf } from './person-utils';

/** One table row as published by the API (points already include penalties). */
export interface StandingRowView {
  position: number;
  participantId: string;
  played: number;
  wins: number;
  draws: number;
  losses: number;
  goalsFor: number;
  goalDifference: number;
  points: number;
  penaltyPoints: number;
  unresolvedTie: boolean;
}

const columns = [
  ['J', 'Jogos', 'played'],
  ['V', 'Vitórias', 'wins'],
  ['E', 'Empates', 'draws'],
  ['D', 'Derrotas', 'losses'],
  ['GP', 'Gols pró', 'goalsFor'],
  ['SG', 'Saldo de gols', 'goalDifference'],
] as const;

/**
 * Group / league table shared by the admin and the public site (photo + club crest on every row). `limit` shows
 * only the top of the table (home panel); `compact` keeps only points, matches and goal difference.
 */
export function StandingsTable({
  title,
  rows,
  personOf,
  limit,
  compact = false,
  qualifiers = 0,
}: {
  title: string;
  rows: readonly StandingRowView[];
  personOf: PersonOf;
  limit?: number;
  compact?: boolean;
  /** Highlights the qualification places (groups then knockout). */
  qualifiers?: number;
}) {
  const shown = columns.filter(([short]) => !compact || short === 'J' || short === 'SG');
  // Phones keep points, matches and goal difference; the other columns appear from the "sm" width up.
  const cell = (short: string) => (short === 'J' || short === 'SG' ? '' : 'hidden sm:table-cell');
  return (
    <Card className="overflow-x-auto p-0">
      <h3 className="px-4 pt-3 font-display font-semibold">{title}</h3>
      <table className="w-full text-left text-sm">
        <thead className="text-xs uppercase tracking-wider text-charcoal-400">
          <tr>
            <th className="w-10 px-3 py-2 sm:w-14">#</th>
            <th className="px-3 py-2">Jogador</th>
            <th className="px-2 py-2 text-right">
              <Hint label="P">Pontos (já com punições descontadas)</Hint>
            </th>
            {shown.map(([short, long]) => (
              <th key={short} className={`px-2 py-2 text-right ${cell(short)}`}>
                <Hint label={short}>{long}</Hint>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.slice(0, limit ?? rows.length).map((r) => (
            <tr
              key={r.participantId}
              className={
                r.position <= qualifiers
                  ? 'border-t border-charcoal-800 bg-gold-500/5'
                  : 'border-t border-charcoal-800'
              }
              data-testid="standing-row"
            >
              <td className="px-3 py-2 whitespace-nowrap">
                {r.unresolvedTie && r.played > 0 ? (
                  <Hint label={r.position}>
                    {
                      'Empatado em todos os critérios configurados no campeonato. A ordem final sai do último critério do regulamento (por exemplo, a partida de desempate).'
                    }
                  </Hint>
                ) : (
                  r.position
                )}
              </td>
              <td className="max-w-0 min-w-32 px-3 py-2 sm:min-w-44">
                <PlayerChip person={personOf(r.participantId)} size="sm" />
              </td>
              <td className="px-2 py-2 text-right font-semibold text-gold-300">
                {r.points}
                {r.penaltyPoints > 0 ? (
                  <span className="ml-1 text-xs font-normal text-danger">(−{r.penaltyPoints})</span>
                ) : null}
              </td>
              {shown.map(([short, , key]) => (
                <td key={short} className={`px-2 py-2 text-right ${cell(short)}`}>
                  {r[key]}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}
