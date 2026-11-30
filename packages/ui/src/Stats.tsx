import {
  countLabel,
  formatStatMatch,
  highlightCards,
  outcomeLabels,
  type Outcome,
  type PublicHighlights,
  type PublicLeader,
  type PublicPlayerStats,
} from '@griffy/contracts';
import { Card } from './Card';
import { cn } from './cn';
import { Hint } from './Hint';
import { PlayerChip } from './Person';
import type { PersonOf } from './person-utils';

/**
 * Statistics display shared by the admin and the public site. Components only show numbers already calculated by
 * the API (stats.json / dashboard.json); they never compute statistics.
 */
export type NameOf = (participantId: string) => string;

export function StatTile({ label, value, hint }: { label: string; value: string | number; hint?: string }) {
  return (
    <Card className="flex flex-col gap-1 p-4">
      <span className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">
        {hint ? <Hint label={label}>{hint}</Hint> : label}
      </span>
      <span className="font-display text-2xl font-bold" data-testid="stat-tile">
        {value}
      </span>
    </Card>
  );
}

const outcomeStyles: Record<Outcome, string> = {
  Win: 'bg-success/20 text-success',
  Draw: 'bg-charcoal-700 text-charcoal-200',
  Loss: 'bg-danger/20 text-danger',
};

/** Last results, oldest to newest (V/E/D). */
export function FormStrip({ form }: { form: readonly Outcome[] }) {
  if (form.length === 0) return <span className="text-charcoal-400">–</span>;
  return (
    <span className="inline-flex gap-0.5" aria-label={form.map((o) => outcomeLabels[o].long).join(', ')}>
      {form.map((o, i) => (
        <span
          key={i}
          aria-hidden="true"
          className={cn(
            'flex size-5 items-center justify-center rounded text-[10px] font-bold',
            outcomeStyles[o],
          )}
        >
          {outcomeLabels[o].short}
        </span>
      ))}
    </span>
  );
}

function leaderNames(leader: PublicLeader, nameOf: NameOf) {
  return leader.participantIds.map(nameOf).join(', ');
}

/** Season/career highlight cards. Missing data shows a dash: nothing is invented. */
export function HighlightsGrid({
  highlights,
  personOf,
}: {
  highlights: PublicHighlights;
  personOf: PersonOf;
}) {
  const nameOf = (id: string) => personOf(id).name;
  const biggest = highlights.biggestWin;
  return (
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3" aria-label="Destaques">
      {highlightCards.map((card) => {
        const leader = highlights[card.key];
        return (
          <Card key={card.key} className="flex flex-col gap-1 p-4" data-testid={`highlight-${card.key}`}>
            <span className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">
              <Hint label={card.label}>{card.hint}</Hint>
            </span>
            {leader ? (
              <>
                {leader.participantIds.length === 1 && leader.participantIds[0] ? (
                  <PlayerChip
                    person={personOf(leader.participantIds[0])}
                    withClub
                    className="font-display text-lg"
                  />
                ) : (
                  <span className="font-display text-lg font-semibold">{leaderNames(leader, nameOf)}</span>
                )}
                <span className="text-sm text-charcoal-300">
                  {countLabel(leader.value, card.unit)} · {countLabel(leader.played, ['jogo', 'jogos'])}
                </span>
              </>
            ) : (
              <span className="text-sm text-charcoal-400">–</span>
            )}
          </Card>
        );
      })}
      <Card className="flex flex-col gap-1 p-4" data-testid="highlight-biggestWin">
        <span className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">
          <Hint label="Maior goleada">Maior diferença de gols; no empate, a partida com mais gols.</Hint>
        </span>
        {biggest ? (
          <>
            <PlayerChip person={personOf(biggest.participantId)} withClub className="font-display text-lg" />
            <span className="text-sm text-charcoal-300">
              {formatStatMatch(biggest)} contra {nameOf(biggest.opponentId)}
            </span>
          </>
        ) : (
          <span className="text-sm text-charcoal-400">–</span>
        )}
      </Card>
    </div>
  );
}

const columns = [
  ['J', 'Jogos', 'played'],
  ['V', 'Vitórias', 'wins'],
  ['E', 'Empates', 'draws'],
  ['D', 'Derrotas', 'losses'],
  ['GP', 'Gols pró', 'goalsFor'],
  ['GC', 'Gols contra', 'goalsAgainst'],
  ['SG', 'Saldo de gols', 'goalDifference'],
  ['P', 'Pontos', 'points'],
] as const;

/** Player table, ordered by the API (points, goal difference, goals for). */
export function PlayerStatsTable({
  players,
  personOf,
  caption,
}: {
  players: readonly PublicPlayerStats[];
  personOf: PersonOf;
  caption: string;
}) {
  if (players.length === 0)
    return <p className="text-sm text-charcoal-400">Nenhuma partida oficial ainda.</p>;
  return (
    <Card className="overflow-x-auto p-0">
      <table className="w-full text-left text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead className="text-xs uppercase tracking-wider text-charcoal-400">
          <tr>
            <th className="px-3 py-2">Jogador</th>
            {columns.map(([short, long]) => (
              <th key={short} className="px-2 py-2 text-right">
                <Hint label={short}>{long}</Hint>
              </th>
            ))}
            <th className="px-2 py-2 text-right">
              <Hint label="%">Aproveitamento: pontos ganhos ÷ pontos possíveis.</Hint>
            </th>
            <th className="px-3 py-2">
              <Hint label="Forma">Últimos 5 jogos, do mais antigo ao mais recente.</Hint>
            </th>
          </tr>
        </thead>
        <tbody>
          {players.map((p) => (
            <tr key={p.participantId} className="border-t border-charcoal-800" data-testid="player-stats-row">
              <td className="px-3 py-2">
                <PlayerChip person={personOf(p.participantId)} size="sm" />
              </td>
              {columns.map(([short, , key]) => (
                <td
                  key={short}
                  className={cn('px-2 py-2 text-right', key === 'points' && 'font-semibold text-gold-300')}
                >
                  {p[key]}
                </td>
              ))}
              <td className="px-2 py-2 text-right">{p.pointsPercentage.toLocaleString('pt-BR')}%</td>
              <td className="px-3 py-2">
                <FormStrip form={p.recentForm} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}

/** Personal records of one player (profile pages). */
export function PlayerRecords({ stats, personOf }: { stats: PublicPlayerStats; personOf: PersonOf }) {
  const nameOf = (id: string) => personOf(id).name;
  const items: [string, string][] = [
    ['Jogos', String(stats.played)],
    ['Vitórias', String(stats.wins)],
    ['Gols', String(stats.goalsFor)],
    ['Aproveitamento', `${stats.pointsPercentage.toLocaleString('pt-BR')}%`],
    ['Sequência de vitórias', String(stats.longestWinStreak)],
    ['Invencibilidade', String(stats.longestUnbeatenStreak)],
    ['Jejum (sem vencer)', String(stats.longestWinlessStreak)],
    [
      'Maior goleada',
      stats.biggestWin
        ? `${formatStatMatch(stats.biggestWin)} em ${nameOf(stats.biggestWin.opponentId)}`
        : '–',
    ],
    [
      'Maior derrota',
      stats.biggestLoss
        ? `${formatStatMatch(stats.biggestLoss)} para ${nameOf(stats.biggestLoss.opponentId)}`
        : '–',
    ],
  ];
  return (
    <dl className="grid gap-x-6 gap-y-2 text-sm sm:grid-cols-2">
      {items.map(([label, value]) => (
        <div key={label} className="flex justify-between gap-3 border-b border-charcoal-800 py-1">
          <dt className="text-charcoal-300">{label}</dt>
          <dd className="font-medium">{value}</dd>
        </div>
      ))}
    </dl>
  );
}
