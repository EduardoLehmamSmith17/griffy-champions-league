import { Link, useParams } from '@tanstack/react-router';
import { ArrowLeft } from 'lucide-react';
import {
  formatScore,
  matchStateLabels,
  positionLabels,
  roleLabels,
  type PublicMatch,
} from '@griffy/contracts';
import { Avatar, Badge, Card, EmptyState, PageHeader, PlayerChip } from '@griffy/ui';
import { CalendarLink } from './calendar-link';
import { FollowButton } from './follow-button';
import { CompetitorAgenda } from './highlights';
import { imageUrl, useMatches, usePeople, useSeasons, useStandings, useTeams } from './data';

const kickOff = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});

/** D14: public page of a Clubs team: crest, squad with captain, matches and campaign of each championship. */
export function TeamPage() {
  const { teamId } = useParams({ strict: false });
  const teams = useTeams();
  const seasons = useSeasons();
  const matches = useMatches();
  const standings = useStandings();
  const personOf = usePeople();

  if (teams.isPending || seasons.isPending || matches.isPending) {
    return (
      <p className="text-sm text-charcoal-300" role="status">
        Carregando time…
      </p>
    );
  }

  const team = teams.data?.teams.find((t) => t.id === teamId);
  if (!team) {
    return (
      <>
        <PageHeader title="Time não encontrado" />
        <EmptyState title="Este time não está publicado" description="Volte para o campeonato." />
      </>
    );
  }

  const games = (matches.data?.matches ?? []).filter((m) => m.homeId === team.id || m.awayId === team.id);
  const seasonName = (id: string) => {
    const s = seasons.data?.seasons.find((x) => x.id === id);
    return s ? `${s.name} · ${s.edition}` : 'Campeonato';
  };

  return (
    <>
      <Link
        to="/campeonato"
        className="mb-4 inline-flex items-center gap-1 text-sm text-charcoal-300 hover:text-gold-300"
      >
        <ArrowLeft aria-hidden="true" className="size-4" /> Campeonato
      </Link>
      <div className="mb-6 flex flex-wrap items-center gap-4">
        <Avatar name={team.name} src={imageUrl(team.crestPath)} className="size-20" />
        <div>
          <h1 className="font-display text-3xl font-bold" data-testid="team-name">
            {team.name}
          </h1>
          <div className="mt-2 flex flex-wrap items-center gap-1">
            <Badge>{team.shortName}</Badge>
            <Badge>{team.platform.name}</Badge>
            <span
              aria-hidden="true"
              className="size-4 rounded-full border border-charcoal-600"
              style={{ backgroundColor: team.primaryColor }}
            />
          </div>
        </div>
        <div className="ml-auto flex flex-wrap items-center gap-2">
          <CalendarLink kind="team" id={team.id} label="Jogos no calendário" />
          <FollowButton kind="teams" id={team.id} name={team.name} />
        </div>
      </div>
      <CompetitorAgenda id={team.id} />
      <div className="flex flex-col gap-4">
        {team.seasons.map((entry) => {
          const row = standings.data?.tables
            .filter((t) => t.seasonId === entry.seasonId)
            .flatMap((t) => t.rows)
            .find((r) => r.participantId === team.id);
          const seasonGames = games.filter((g) => g.seasonId === entry.seasonId);
          return (
            <Card key={entry.seasonId} className="flex flex-col gap-4" data-testid="team-season">
              <h2 className="font-display text-lg font-semibold">{seasonName(entry.seasonId)}</h2>
              {row ? (
                <p className="text-sm text-charcoal-300" data-testid="team-campaign">
                  {row.position}º lugar · {row.points} pts · {row.played} jogos · {row.wins}V {row.draws}E{' '}
                  {row.losses}D · saldo {row.goalDifference}
                </p>
              ) : null}
              <div>
                <h3 className="mb-2 text-sm font-semibold text-charcoal-300">
                  Elenco ({entry.roster.length})
                </h3>
                <ul className="grid gap-2 sm:grid-cols-2" aria-label="Elenco" data-testid="team-roster">
                  {entry.roster.map((player) => (
                    <li
                      key={player.participantId}
                      className="flex min-w-0 items-center gap-3 rounded-lg bg-charcoal-900 px-3 py-2 text-sm"
                    >
                      <Link
                        to="/jogadores/$participantId"
                        params={{ participantId: player.participantId }}
                        className="flex min-w-0 flex-1 hover:text-gold-300"
                      >
                        <PlayerChip person={personOf(player.participantId)} size="sm" />
                      </Link>
                      <span className="shrink-0 text-xs text-charcoal-400">
                        {positionLabels[player.position]}
                        {player.role !== 'Player' ? ` · ${roleLabels[player.role]}` : ''}
                      </span>
                    </li>
                  ))}
                </ul>
              </div>
              {seasonGames.length > 0 ? (
                <div>
                  <h3 className="mb-2 text-sm font-semibold text-charcoal-300">Jogos</h3>
                  <ul className="flex flex-col divide-y divide-charcoal-800 text-sm">
                    {seasonGames.map((m) => (
                      <TeamGame key={m.id} match={m} name={(id) => personOf(id).name} />
                    ))}
                  </ul>
                </div>
              ) : null}
            </Card>
          );
        })}
      </div>
    </>
  );
}

function TeamGame({ match, name }: { match: PublicMatch; name: (id: string) => string }) {
  return (
    <li className="flex flex-wrap items-center justify-between gap-2 py-2">
      <span className="min-w-0">
        {name(match.homeId)}{' '}
        <span className="font-display font-bold text-gold-300">
          {match.state === 'Scheduled' || match.state === 'Voided' ? 'x' : formatScore(match)}
        </span>{' '}
        {name(match.awayId)}
      </span>
      <span className="flex items-center gap-2 text-xs text-charcoal-400">
        {match.scheduledAt && match.state === 'Scheduled'
          ? kickOff.format(new Date(match.scheduledAt))
          : null}
        <Badge>{matchStateLabels[match.state]}</Badge>
      </span>
    </li>
  );
}
