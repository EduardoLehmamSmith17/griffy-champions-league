import {
  legLabel,
  scoreParts,
  matchSections,
  restingInRound,
  matchStateLabels,
  resultEventLabels,
  tieBreakerLabels,
  type PublicMatch,
  type PublicSeason,
  type PublicStandings,
} from '@griffy/contracts';
import {
  Badge,
  BracketTree,
  Card,
  EmptyState,
  PageHeader,
  PlayerChip,
  StandingsTable,
  type PersonOf,
} from '@griffy/ui';
import { Link } from '@tanstack/react-router';
import { useMatches, usePeople, useShownSeason, useStandings } from './data';
import type { PublicPage } from './navigation';

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});
const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

function Loading({ page, what }: { page: PublicPage; what: string }) {
  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <p className="text-sm text-charcoal-300" role="status">
        Carregando {what}…
      </p>
    </>
  );
}

function Empty({ page, failed }: { page: PublicPage; failed: boolean }) {
  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <EmptyState
        icon={page.icon}
        title={failed ? 'Não foi possível carregar os dados' : page.emptyTitle}
        description="Os jogos aparecem aqui depois do sorteio oficial e da geração do calendário."
      />
    </>
  );
}

/** D16: kick-off in São Paulo time. */
const kickOff = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
});

export function GamesPage({ page }: { page: PublicPage }) {
  const { manifest, seasons, season } = useShownSeason();
  const matches = useMatches();
  const personOf = usePeople(season?.id);
  if (manifest.isPending || seasons.isPending || matches.isPending)
    return <Loading page={page} what="jogos" />;
  const list = season ? (matches.data?.matches ?? []).filter((m) => m.seasonId === season.id) : [];
  if (!season || list.length === 0) return <Empty page={page} failed={matches.isError || seasons.isError} />;

  return (
    <>
      <PageHeader
        eyebrow={season.gameVersion}
        title={`${page.label} · ${season.name}`}
        description={season.edition}
      />
      <SeasonGames season={season} games={list} personOf={personOf} />
    </>
  );
}

/** Matches of one championship by division and round (Jogos and the competition page, E5). */
export function SeasonGames({
  season,
  games: list,
  personOf,
}: {
  season: PublicSeason;
  games: readonly PublicMatch[];
  personOf: PersonOf;
}) {
  return (
    <div className="flex flex-col gap-6">
      {season.divisions.map((division) => {
        const games = list.filter((m) => m.divisionId === division.id);
        if (games.length === 0) return null;
        return (
          <section key={division.id} className="flex flex-col gap-3">
            <h2 className="font-display text-xl font-semibold">{division.name}</h2>
            {matchSections(games).map((section) => {
              const resting = section.knockout ? [] : restingInRound(games, section.matches[0]?.round ?? 0);
              return (
                <Card
                  key={section.key}
                  className={section.knockout ? 'flex flex-col gap-1 border-gold-700' : 'flex flex-col gap-1'}
                >
                  <h3 className="text-sm font-semibold uppercase tracking-wider text-charcoal-300">
                    {section.title}
                  </h3>
                  {resting.length > 0 ? (
                    <p className="text-xs text-charcoal-400" data-testid="resting">
                      Folga nesta rodada: {resting.map((id) => personOf(id).name).join(', ')}
                    </p>
                  ) : null}
                  <ul className="flex flex-col divide-y divide-charcoal-800">
                    {section.matches.map((m) => (
                      <GameRow key={m.id} match={m} personOf={personOf} leg={legLabel(m, games)} />
                    ))}
                  </ul>
                </Card>
              );
            })}
          </section>
        );
      })}
    </div>
  );
}

export function GameRow({
  match,
  personOf,
  leg = null,
}: {
  match: PublicMatch;
  personOf: PersonOf;
  leg?: 'Ida' | 'Volta' | null;
}) {
  const parts = scoreParts(match);
  const corrected = match.history.filter((e) => e.publicReason);
  return (
    <li className="flex flex-col gap-1 py-2" data-testid="game">
      {/* Fixed columns (tag | home | score | away | status): every row lines up, whatever the names and clubs. */}
      <div className="flex flex-col gap-2 md:grid md:grid-cols-[6.5rem_minmax(0,1fr)_11rem] md:items-center md:gap-3">
        <span className="flex gap-1">
          {match.group ? <Badge>Grupo {match.group}</Badge> : null}
          {leg ? <Badge>{leg}</Badge> : null}
        </span>
        <div className="grid grid-cols-[minmax(0,1fr)_minmax(4.5rem,auto)_minmax(0,1fr)] items-center gap-2">
          <PlayerChip
            person={personOf(match.homeId)}
            withClub
            className="flex-row-reverse justify-self-end text-right [&>span:last-child]:items-end"
          />
          <Link
            to="/partidas/$matchId"
            params={{ matchId: match.id }}
            className="flex flex-col items-center text-center font-display text-lg font-bold whitespace-nowrap text-gold-300 hover:underline"
            title="Detalhes da partida"
          >
            {match.state === 'Voided' ? '—' : parts.score}
            {match.state !== 'Voided' && parts.shootout ? (
              <span className="font-sans text-[0.65rem] font-medium text-charcoal-300">{parts.shootout}</span>
            ) : null}
          </Link>
          <PlayerChip person={personOf(match.awayId)} withClub className="justify-self-start" />
        </div>
        <span className="flex items-center justify-end gap-2">
          <Badge className={match.state === 'Scheduled' ? '' : 'border-gold-600 text-gold-300'}>
            {matchStateLabels[match.state]}
          </Badge>
          {match.scheduledAt && match.state === 'Scheduled' ? (
            <span className="text-xs text-charcoal-300" data-testid="kick-off">
              {kickOff.format(new Date(match.scheduledAt))}
            </span>
          ) : match.deadline && match.state === 'Scheduled' ? (
            <span className="text-xs text-charcoal-400">até {dateOnly(match.deadline)}</span>
          ) : null}
        </span>
      </div>
      {corrected.length > 0 ? (
        <details className="text-xs text-charcoal-300">
          <summary className="cursor-pointer">Histórico público ({corrected.length})</summary>
          <ul className="mt-1 flex flex-col gap-1">
            {corrected.map((e) => (
              <li key={e.sequence}>
                {resultEventLabels[e.type]} · {dateTime.format(new Date(e.recordedAt))} — {e.publicReason}
              </li>
            ))}
          </ul>
        </details>
      ) : null}
    </li>
  );
}

/**
 * Progress of a championship (requested on 30/11/2026): the knockout tree when it exists, then the group tables
 * (qualification places highlighted) and the public list of penalties. Shared by Tabelas and Campeonato atual.
 */
export function SeasonProgress({
  season,
  standings,
  personOf,
}: {
  season: PublicSeason;
  standings: PublicStandings | undefined;
  personOf: PersonOf;
}) {
  const tables = (standings?.tables ?? []).filter((t) => t.seasonId === season.id);
  const penalties = (standings?.penalties ?? []).filter((x) => x.seasonId === season.id);
  return (
    <div className="flex flex-col gap-6">
      {season.divisions.map((d) =>
        d.bracket.length > 0 ? (
          <section key={d.id} className="flex flex-col gap-3">
            <h2 className="font-display text-xl font-semibold">Mata-mata · {d.name}</h2>
            <BracketTree ties={d.bracket} personOf={personOf} />
          </section>
        ) : null,
      )}
      {tables.length > 0 ? (
        <div className="grid gap-4 2xl:grid-cols-2">
          {tables.map((t) => {
            const division = season.divisions.find((d) => d.id === t.divisionId);
            return (
              <StandingsTable
                key={`${t.divisionId}-${t.group ?? ''}`}
                title={`${division?.name ?? 'Divisão'}${t.group ? ` · Grupo ${t.group}` : ''}`}
                rows={t.rows}
                personOf={personOf}
                qualifiers={
                  division?.format === 'GroupsThenKnockout' && t.group ? division.qualifiersPerGroup : 0
                }
              />
            );
          })}
        </div>
      ) : null}
      {penalties.length > 0 ? (
        <Card className="flex flex-col gap-2">
          <h2 className="font-display text-lg font-semibold">Punições</h2>
          <ul className="flex flex-col gap-1 text-sm text-charcoal-300" data-testid="penalties">
            {penalties.map((x) => (
              <li key={`${x.participantId}-${x.createdAt}`}>
                <span className="font-medium text-ivory">{personOf(x.participantId).name}</span>: −{x.points}{' '}
                pontos — {x.publicReason}
              </li>
            ))}
          </ul>
        </Card>
      ) : null}
    </div>
  );
}

export function TablesPage({ page }: { page: PublicPage }) {
  const { manifest, seasons, season } = useShownSeason();
  const standings = useStandings();
  const personOf = usePeople(season?.id);
  if (manifest.isPending || seasons.isPending || standings.isPending)
    return <Loading page={page} what="tabelas" />;
  const hasData =
    !!season &&
    ((standings.data?.tables ?? []).some((t) => t.seasonId === season.id) ||
      season.divisions.some((d) => d.bracket.length > 0));
  if (!season || !hasData) return <Empty page={page} failed={standings.isError || seasons.isError} />;

  return (
    <>
      <PageHeader
        eyebrow={season.gameVersion}
        title={`${page.label} · ${season.name}`}
        description={season.edition}
      />
      <p className="mb-4 text-sm text-charcoal-300">
        Critérios: {season.rules.tieBreakers.map((t) => tieBreakerLabels[t]).join(' → ')}. WO conta como
        resultado; punições descontam pontos.
      </p>
      <SeasonProgress season={season} standings={standings.data} personOf={personOf} />
    </>
  );
}

/** Public corrections history (Transparência): every correction, WO, punishment and void with its public reason. */
export function CorrectionsHistory() {
  const { season } = useShownSeason();
  const matches = useMatches();
  const personOf = usePeople(season?.id);
  if (!season || !matches.data) return null;
  const events = matches.data.matches
    .filter((m) => m.seasonId === season.id)
    .flatMap((m) => m.history.filter((e) => e.publicReason).map((e) => ({ match: m, event: e })))
    .sort((a, b) => b.event.recordedAt.localeCompare(a.event.recordedAt));

  return (
    <Card className="flex flex-col gap-3">
      <h2 className="font-display text-lg font-semibold">Histórico de correções</h2>
      {events.length === 0 ? (
        <p className="text-sm text-charcoal-300">Nenhuma correção, WO, punição ou anulação até agora.</p>
      ) : (
        <ul className="flex flex-col gap-2 text-sm">
          {events.map(({ match, event }) => (
            <li key={`${match.id}-${String(event.sequence)}`} data-testid="correction">
              <span className="font-medium">
                {personOf(match.homeId).name} x {personOf(match.awayId).name}
              </span>{' '}
              · {resultEventLabels[event.type]}
              {event.homeGoals != null && event.type !== 'DoubleDefeat'
                ? ` (${String(event.homeGoals)} x ${String(event.awayGoals)})`
                : ''}{' '}
              · {dateTime.format(new Date(event.recordedAt))}
              <span className="block text-charcoal-300">Motivo: {event.publicReason}</span>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
