import { Link } from '@tanstack/react-router';
import { seasonStatusLabels, type PublicSeason } from '@griffy/contracts';
import { Badge, Card } from '@griffy/ui';
import { AgendaList } from './agenda';
import { useMatches, usePeople, useSeasons } from './data';
import {
  agenda,
  whenLabel,
  competitionsOf,
  involves,
  isActive,
  nextMatchOf,
  opponentOf,
} from './event-utils';
import { useFollows } from './follow';

function CompetitionLinks({ seasons, label }: { seasons: readonly PublicSeason[]; label: string }) {
  if (seasons.length === 0) return <p className="text-sm text-charcoal-400">Nenhuma competição ativa.</p>;
  return (
    <ul className="flex flex-col gap-1 text-sm" aria-label={label}>
      {seasons.map((s) => (
        <li key={s.id} className="flex flex-wrap items-center justify-between gap-2">
          <Link to="/campeonatos/$seasonId" params={{ seasonId: s.id }} className="hover:text-gold-300">
            {s.name} · {s.edition}
          </Link>
          <Badge>{seasonStatusLabels[s.status]}</Badge>
        </li>
      ))}
    </ul>
  );
}

/**
 * E5 (D25): what the visitor follows, on the home page: "meus jogos", "minhas competições" and the next opponent
 * of each followed player or team. Shown only when something is followed in this browser.
 */
export function MyHighlights() {
  const { follows, any } = useFollows();
  const seasons = useSeasons();
  const matches = useMatches();
  const personOf = usePeople();
  if (!any || !seasons.data || !matches.data) return null;

  const competitors = [...follows.participants, ...follows.teams];
  const all = matches.data.matches;
  const mine = all.filter(
    (m) => follows.seasons.includes(m.seasonId) || competitors.some((id) => involves(m, id)),
  );
  const { upcoming } = agenda(mine, 6);
  const myCompetitions = seasons.data.seasons.filter(
    (s) =>
      isActive(s) &&
      (follows.seasons.includes(s.id) || competitors.some((id) => competitionsOf([s], id).length > 0)),
  );

  return (
    <Card className="flex flex-col gap-4" data-testid="my-highlights">
      <h2 className="font-display text-lg font-semibold">Seguindo</h2>
      {competitors.length > 0 ? (
        <div>
          <h3 className="mb-1 text-xs font-semibold uppercase tracking-wider text-charcoal-400">
            Próximo adversário
          </h3>
          <ul className="flex flex-col gap-1 text-sm" aria-label="Próximo adversário">
            {competitors.map((id) => {
              const next = nextMatchOf(all, id);
              return (
                <li key={id}>
                  <span className="font-medium">{personOf(id).name}</span>:{' '}
                  {next ? (
                    <Link
                      to="/partidas/$matchId"
                      params={{ matchId: next.id }}
                      className="hover:text-gold-300"
                    >
                      x {personOf(opponentOf(next, id)).name} · {whenLabel(next)}
                    </Link>
                  ) : (
                    <span className="text-charcoal-400">sem jogo marcado</span>
                  )}
                </li>
              );
            })}
          </ul>
        </div>
      ) : null}
      <div>
        <h3 className="mb-1 text-xs font-semibold uppercase tracking-wider text-charcoal-400">Meus jogos</h3>
        <AgendaList
          matches={upcoming}
          seasons={seasons.data.seasons}
          label="Meus jogos"
          empty="Nenhum jogo marcado."
        />
      </div>
      <div>
        <h3 className="mb-1 text-xs font-semibold uppercase tracking-wider text-charcoal-400">
          Minhas competições
        </h3>
        <CompetitionLinks seasons={myCompetitions} label="Minhas competições" />
      </div>
    </Card>
  );
}

/**
 * E5 (D25): the personal page of a player or team: active competitions in every event, next matches and latest
 * results (the .ics calendar link stays where it was).
 */
export function CompetitorAgenda({ id }: { id: string }) {
  const seasons = useSeasons();
  const matches = useMatches();
  if (!seasons.data || !matches.data) return null;
  const competitions = competitionsOf(seasons.data.seasons, id).filter(isActive);
  const { upcoming, recent } = agenda(
    matches.data.matches.filter((m) => involves(m, id)),
    8,
  );
  if (competitions.length === 0 && upcoming.length === 0 && recent.length === 0) return null;
  return (
    <div className="mb-6 grid gap-4 lg:grid-cols-3" data-testid="competitor-agenda">
      <Card>
        <h2 className="mb-2 font-display text-lg font-semibold">Competições ativas</h2>
        <CompetitionLinks seasons={competitions} label="Competições ativas" />
      </Card>
      <Card>
        <h2 className="mb-2 font-display text-lg font-semibold">Próximos jogos</h2>
        <AgendaList
          matches={upcoming}
          seasons={seasons.data.seasons}
          label="Próximos jogos"
          empty="Nenhum jogo marcado."
        />
      </Card>
      <Card>
        <h2 className="mb-2 font-display text-lg font-semibold">Últimos resultados</h2>
        <AgendaList
          matches={recent}
          seasons={seasons.data.seasons}
          label="Últimos resultados"
          empty="Nenhum resultado ainda."
        />
      </Card>
    </div>
  );
}
