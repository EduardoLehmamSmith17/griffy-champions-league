import { Link } from '@tanstack/react-router';
import { positionLabels, type PlayerPosition, type PublicIndividualStats } from '@griffy/contracts';
import { Badge, Card, PlayerChip, type Person } from '@griffy/ui';

const order: PlayerPosition[] = ['Goalkeeper', 'Defender', 'Midfielder', 'Forward'];

type Player = PublicIndividualStats['players'][number];

/**
 * D17: individual highlights of a Clubs championship (only published when the organizer turned them on). Numbers
 * come from the match sheets that add up to the official score.
 */
export function IndividualHighlights({
  individual,
  personOf,
}: {
  individual: PublicIndividualStats;
  personOf: (id: string) => Person;
}) {
  const top = (key: 'goals' | 'assists' | 'manOfTheMatch') =>
    individual.players.filter((p) => p[key] > 0).sort((a, b) => b[key] - a[key] || a.matches - b.matches);

  return (
    <section className="mt-6 flex flex-col gap-4" data-testid="individual-highlights">
      <h2 className="font-display text-2xl font-semibold">Destaques individuais</h2>
      <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-4">
        <Ranking
          title="Artilharia"
          testId="top-scorers"
          rows={top('goals')}
          value={(p) => p.goals}
          personOf={personOf}
        />
        <Ranking
          title="Assistências"
          testId="top-assists"
          rows={top('assists')}
          value={(p) => p.assists}
          personOf={personOf}
        />
        <Ranking
          title="Craque da partida"
          testId="top-motm"
          rows={top('manOfTheMatch')}
          value={(p) => p.manOfTheMatch}
          personOf={personOf}
        />
        <Card className="flex flex-col gap-2" data-testid="best-goalkeeper">
          <h3 className="font-display text-lg font-semibold">Goleiro menos vazado</h3>
          <p className="text-xs text-charcoal-400">
            Média por jogo, com pelo menos metade dos jogos do time.
          </p>
          {individual.goalkeepers.length === 0 ? (
            <p className="text-sm text-charcoal-400">Ninguém com jogos suficientes ainda.</p>
          ) : (
            <ol className="flex flex-col divide-y divide-charcoal-800 text-sm">
              {individual.goalkeepers.slice(0, 5).map((g, i) => (
                <li key={g.participantId} className="flex items-center justify-between gap-2 py-1.5">
                  <PlayerLink id={g.participantId} personOf={personOf} rank={i + 1} />
                  <span className="shrink-0 text-xs text-charcoal-400">
                    <span className="font-display text-base font-bold text-gold-300">
                      {g.average.toFixed(2)}
                    </span>{' '}
                    · {g.matches} j
                  </span>
                </li>
              ))}
            </ol>
          )}
        </Card>
      </div>
      {individual.allStars.players.length > 0 ? (
        <Card className="flex flex-col gap-3" data-testid="all-stars">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 className="font-display text-lg font-semibold">Seleção do campeonato</h3>
            <Badge>
              {individual.allStars.source === 'organizer' ? 'Escolhida pela organização' : 'Pelos números'}
            </Badge>
          </div>
          <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {order.flatMap((position) =>
              individual.allStars.players
                .filter((p) => p.position === position)
                .map((p) => (
                  <li
                    key={p.participantId}
                    className="flex items-center justify-between gap-2 rounded-lg bg-charcoal-900 px-3 py-2 text-sm"
                  >
                    <PlayerLink id={p.participantId} personOf={personOf} />
                    <span className="shrink-0 text-xs text-charcoal-400">{positionLabels[p.position]}</span>
                  </li>
                )),
            )}
          </ul>
        </Card>
      ) : null}
    </section>
  );
}

function Ranking({
  title,
  testId,
  rows,
  value,
  personOf,
}: {
  title: string;
  testId: string;
  rows: Player[];
  value: (p: Player) => number;
  personOf: (id: string) => Person;
}) {
  return (
    <Card className="flex flex-col gap-2" data-testid={testId}>
      <h3 className="font-display text-lg font-semibold">{title}</h3>
      {rows.length === 0 ? (
        <p className="text-sm text-charcoal-400">Sem números ainda.</p>
      ) : (
        <ol className="flex flex-col divide-y divide-charcoal-800 text-sm">
          {rows.slice(0, 5).map((p, i) => (
            <li key={p.participantId} className="flex items-center justify-between gap-2 py-1.5">
              <PlayerLink
                id={p.participantId}
                personOf={personOf}
                rank={i + 1}
                team={personOf(p.teamId).name}
              />
              <span className="font-display text-base font-bold text-gold-300">{value(p)}</span>
            </li>
          ))}
        </ol>
      )}
    </Card>
  );
}

function PlayerLink({
  id,
  personOf,
  rank,
  team,
}: {
  id: string;
  personOf: (id: string) => Person;
  rank?: number;
  team?: string;
}) {
  return (
    <Link
      to="/jogadores/$participantId"
      params={{ participantId: id }}
      className="flex min-w-0 items-center gap-2 hover:text-gold-300"
    >
      {rank ? <span className="w-4 shrink-0 text-xs text-charcoal-400">{rank}</span> : null}
      <PlayerChip person={personOf(id)} size="sm" />
      {team ? <span className="truncate text-xs text-charcoal-400">{team}</span> : null}
    </Link>
  );
}
