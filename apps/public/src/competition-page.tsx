import { Link, useParams } from '@tanstack/react-router';
import { ChevronRight } from 'lucide-react';
import {
  formatScore,
  legLabel,
  matchStateLabels,
  resultEventLabels,
  seasonModality,
  type PublicEvent,
  type PublicSeason,
} from '@griffy/contracts';
import { Badge, Card, EmptyState, PageHeader, PlayerChip, type Person } from '@griffy/ui';
import { useEvents, useMatches, usePeople, useSeasons } from './data';
import { eventOf, whenLabel } from './event-utils';
import { FollowButton } from './follow-button';
import { SeasonGames } from './results-page';
import { SeasonView } from './season-page';

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

/** Event → competition → match, with a way back at every level (D25). */
function Breadcrumb({
  event,
  season,
  match,
}: {
  event: PublicEvent | null;
  season: PublicSeason;
  match?: string;
}) {
  // A standalone event has the championship's own id and name: no separate level to show.
  const showEvent = event && event.id !== season.id;
  return (
    <nav aria-label="Você está em" className="mb-4 text-sm text-charcoal-300">
      <ol className="flex flex-wrap items-center gap-1">
        <li>
          <Link to="/eventos" className="hover:text-gold-300">
            Eventos
          </Link>
        </li>
        {showEvent ? (
          <li className="flex items-center gap-1">
            <ChevronRight aria-hidden="true" className="size-4" />
            <Link to="/eventos/$eventId" params={{ eventId: event.id }} className="hover:text-gold-300">
              {event.name}
            </Link>
          </li>
        ) : null}
        <li className="flex items-center gap-1">
          <ChevronRight aria-hidden="true" className="size-4" />
          {match ? (
            <Link
              to="/campeonatos/$seasonId"
              params={{ seasonId: season.id }}
              className="hover:text-gold-300"
            >
              {season.name} · {season.edition}
            </Link>
          ) : (
            <span aria-current="page">
              {season.name} · {season.edition}
            </span>
          )}
        </li>
        {match ? (
          <li className="flex items-center gap-1">
            <ChevronRight aria-hidden="true" className="size-4" />
            <span aria-current="page">{match}</span>
          </li>
        ) : null}
      </ol>
    </nav>
  );
}

function Loading({ what }: { what: string }) {
  return (
    <p className="text-sm text-charcoal-300" role="status">
      Carregando {what}…
    </p>
  );
}

/** D25: one competition of an event, with only its own information (table, matches, rules). */
export function CompetitionPage() {
  const { seasonId } = useParams({ strict: false });
  const seasons = useSeasons();
  const events = useEvents();
  const matches = useMatches();
  const personOf = usePeople(seasonId);
  if (seasons.isPending || matches.isPending) return <Loading what="campeonato" />;
  const season = seasons.data?.seasons.find((s) => s.id === seasonId);
  if (!season) {
    return (
      <>
        <PageHeader title="Campeonato não encontrado" />
        <EmptyState title="Este campeonato não está publicado" description="Volte para os eventos." />
      </>
    );
  }
  const games = (matches.data?.matches ?? []).filter((m) => m.seasonId === season.id);
  return (
    <>
      <SeasonView
        season={season}
        before={<Breadcrumb event={eventOf(events.data?.events ?? [], season.id)} season={season} />}
        actions={<FollowButton kind="seasons" id={season.id} name={season.name} />}
      />
      <nav
        aria-label="Mais deste campeonato"
        className="mt-4 flex flex-wrap gap-3 text-sm"
        data-testid="competition-links"
      >
        <a
          href={`/regulamento?campeonato=${encodeURIComponent(season.id)}`}
          className="text-gold-300 hover:underline"
        >
          Regulamento deste campeonato
        </a>
        <Link to="/transparencia" className="text-gold-300 hover:underline">
          Transparência (sorteios e correções)
        </Link>
        <Link to="/rankings" className="text-gold-300 hover:underline">
          Rankings
        </Link>
      </nav>
      {games.length > 0 ? (
        <section className="mt-6" aria-labelledby="competition-games">
          <h2 id="competition-games" className="mb-3 font-display text-2xl font-semibold">
            Jogos
          </h2>
          <SeasonGames season={season} games={games} personOf={personOf} />
        </section>
      ) : null}
    </>
  );
}

function Side({ id, teams, person }: { id: string; teams: boolean; person: Person }) {
  return (
    <Link
      to={teams ? '/times/$teamId' : '/jogadores/$participantId'}
      params={teams ? { teamId: id } : { participantId: id }}
      className="min-w-0 hover:text-gold-300"
    >
      <PlayerChip person={person} withClub />
    </Link>
  );
}

/** D25: one match: both sides, score, when, the round and its public history. */
export function MatchPage() {
  const { matchId } = useParams({ strict: false });
  const seasons = useSeasons();
  const events = useEvents();
  const matches = useMatches();
  const match = matches.data?.matches.find((m) => m.id === matchId);
  const personOf = usePeople(match?.seasonId);
  if (seasons.isPending || matches.isPending) return <Loading what="partida" />;
  const season = seasons.data?.seasons.find((s) => s.id === match?.seasonId);
  if (!match || !season) {
    return (
      <>
        <PageHeader title="Partida não encontrada" />
        <EmptyState title="Esta partida não está publicada" description="Volte para o campeonato." />
      </>
    );
  }

  const division = season.divisions.find((d) => d.id === match.divisionId);
  const teams = seasonModality(season) === 'Clubs';
  const home = personOf(match.homeId);
  const away = personOf(match.awayId);
  const where = [
    division && season.divisions.length > 1 ? division.name : null,
    match.group ? `Grupo ${match.group}` : null,
    match.roundName ?? `Rodada ${String(match.round)}`,
    legLabel(match, matches.data?.matches ?? []),
  ].filter(Boolean);

  return (
    <>
      <Breadcrumb
        event={eventOf(events.data?.events ?? [], season.id)}
        season={season}
        match={`${home.name} x ${away.name}`}
      />
      <PageHeader
        eyebrow={where.join(' · ')}
        title={`${home.name} x ${away.name}`}
        description={whenLabel(match)}
      />
      <Card className="flex flex-col items-center gap-4" data-testid="match-detail">
        <div className="grid w-full grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)] items-center gap-3">
          <span className="justify-self-end">
            <Side id={match.homeId} teams={teams} person={home} />
          </span>
          <span className="font-display text-3xl font-bold text-gold-300" data-testid="match-score">
            {match.state === 'Voided' || match.state === 'Scheduled' ? 'x' : formatScore(match)}
          </span>
          <span className="justify-self-start">
            <Side id={match.awayId} teams={teams} person={away} />
          </span>
        </div>
        <Badge>{matchStateLabels[match.state]}</Badge>
        <div className="flex flex-wrap justify-center gap-2">
          <FollowButton kind={teams ? 'teams' : 'participants'} id={match.homeId} name={home.name} />
          <FollowButton kind={teams ? 'teams' : 'participants'} id={match.awayId} name={away.name} />
        </div>
      </Card>
      {match.history.some((e) => e.publicReason) ? (
        <Card className="mt-4">
          <h2 className="font-display text-lg font-semibold">Histórico público</h2>
          <ul className="mt-2 flex flex-col gap-1 text-sm text-charcoal-300">
            {match.history
              .filter((e) => e.publicReason)
              .map((e) => (
                <li key={e.sequence}>
                  {resultEventLabels[e.type]} · {dateTime.format(new Date(e.recordedAt))} — {e.publicReason}
                </li>
              ))}
          </ul>
        </Card>
      ) : null}
    </>
  );
}
