import {
  clubsRuleLines,
  eventTypeLabels,
  seasonSchedule,
  clubAllocationLabels,
  formatLabels,
  modalityLabels,
  platformPolicyLabels,
  seasonModality,
  squadRuleLines,
  seasonStatusLabels,
  tieBreakerLabels,
  type PublicSeason,
} from '@griffy/contracts';
import type { ReactNode } from 'react';
import { Link } from '@tanstack/react-router';
import { Badge, Card, EmptyState, PageHeader, PlayerChip } from '@griffy/ui';
import { CalendarLink } from './calendar-link';
import { useCurrentSeason, usePeople, useStandings, useStats } from './data';
import { IndividualHighlights } from './individual-stats';
import { SeasonProgress } from './results-page';
import type { PublicPage } from './navigation';

const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const money = (cents: number) => brl.format(cents / 100);

type Entrant = PublicSeason['divisions'][number]['entrants'][number];

const entrantDetail = (entrant: Entrant) =>
  `${entrant.platform}${entrant.club ? ` · ${entrant.club}` : ''}${
    entrant.clubDefinedByOrganizer ? ' (definido pela organização)' : ''
  }`;

const dateFormatter = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'long',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

export function CurrentSeasonPage({ page }: { page: PublicPage }) {
  const { manifest, seasons, current } = useCurrentSeason();

  if (manifest.isPending || (manifest.isSuccess && seasons.isPending)) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <p className="text-sm text-charcoal-300" role="status">
          Carregando campeonato…
        </p>
      </>
    );
  }

  if (!current) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <EmptyState
          icon={page.icon}
          title={seasons.isError ? 'Não foi possível carregar o campeonato' : page.emptyTitle}
          description="Quando o organizador abrir as inscrições, o campeonato aparece aqui."
        />
      </>
    );
  }

  return <SeasonView season={current} />;
}

/**
 * One championship: header, progress (bracket and tables), divisions with entrants and the engine rules.
 * Shared by "Campeonato atual" and the competition page of an event (E5).
 */
export function SeasonView({
  season: current,
  before,
  actions,
}: {
  season: PublicSeason;
  before?: ReactNode;
  actions?: ReactNode;
}) {
  const standings = useStandings();
  const personOf = usePeople(current.id);
  const stats = useStats();
  const modality = seasonModality(current);
  const ultimateTeam = modality === 'UltimateTeam';
  const clubs = modality === 'Clubs';
  const schedule = seasonSchedule(current);
  // D17: only present when the Clubs championship publishes individual statistics.
  const individual = stats.data?.seasons.find((s) => s.seasonId === current.id)?.individual;

  return (
    <>
      {before}
      <PageHeader
        eyebrow={
          modality === 'RealClubs'
            ? current.gameVersion
            : `${current.gameVersion} · ${modalityLabels[modality]}`
        }
        title={`${current.name} · ${current.edition}`}
        description={seasonStatusLabels[current.status]}
      />
      <div className="mb-4 flex flex-wrap items-center gap-2">
        <CalendarLink kind="season" id={current.id} label="Adicionar jogos ao calendário" />
        {actions}
      </div>
      <div className="mb-6">
        <SeasonProgress season={current} standings={standings.data} personOf={personOf} />
      </div>
      <div className="grid gap-4 lg:grid-cols-[1fr_22rem]">
        <div className="flex flex-col gap-4">
          {current.divisions.map((division) => (
            <Card key={division.id} className="flex flex-col gap-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="font-display text-lg font-semibold">{division.name}</h2>
                <Badge>{formatLabels[division.format]}</Badge>
              </div>
              <dl className="grid gap-2 text-sm sm:grid-cols-2">
                <div>
                  <dt className="text-charcoal-400">Jogos</dt>
                  <dd>{division.homeAndAway ? 'Ida e volta' : 'Turno único'}</dd>
                </div>
                <div>
                  <dt className="text-charcoal-400">1ª fase</dt>
                  <dd>{platformPolicyLabels[division.firstStagePolicy]}</dd>
                </div>
                {division.format === 'Groups' || division.format === 'GroupsThenKnockout' ? (
                  <div>
                    <dt className="text-charcoal-400">Grupos</dt>
                    <dd>
                      ~{division.targetGroupSize} por grupo
                      {division.format === 'GroupsThenKnockout'
                        ? `, ${division.qualifiersPerGroup} classificados`
                        : ''}
                    </dd>
                  </div>
                ) : null}
                {division.format === 'Knockout' || division.format === 'GroupsThenKnockout' ? (
                  <div>
                    <dt className="text-charcoal-400">Mata-mata</dt>
                    <dd>
                      {division.twoLeggedKnockout ? 'Ida e volta' : 'Jogo único'}
                      {division.singleLegFinal ? ', final em jogo único' : ''}
                      {division.thirdPlaceMatch ? ', disputa de 3º lugar' : ''}
                    </dd>
                  </div>
                ) : null}
                <div>
                  <dt className="text-charcoal-400">{ultimateTeam || clubs ? 'Times' : 'Clubes'}</dt>
                  <dd>
                    {ultimateTeam
                      ? 'Ultimate Team de cada jogador'
                      : clubs
                        ? 'Times de Clubs com elenco'
                        : clubAllocationLabels[division.clubAllocation]}
                  </dd>
                </div>
              </dl>
              {division.prize ? (
                <div
                  className="rounded-lg border border-gold-700/60 bg-charcoal-900 p-3 text-sm"
                  data-testid="prize"
                >
                  <p className="font-medium text-gold-300">Premiação: {money(division.prize.totalCents)}</p>
                  <p className="mt-1 text-charcoal-300">
                    Inscrição de {money(division.prize.entryFeeCents)} por jogador. Campeão{' '}
                    {money(division.prize.championCents)} (50%) · Vice {money(division.prize.runnerUpCents)}{' '}
                    (30%) · Administração {money(division.prize.administrationCents)} (20%).
                  </p>
                </div>
              ) : null}
              {division.platformMerges.length > 0 ? (
                <div className="rounded-lg border border-gold-700/60 bg-charcoal-900 p-3 text-sm">
                  <p className="font-medium text-gold-300">Exceção de plataforma autorizada</p>
                  {division.platformMerges.map((merge) => (
                    <p key={merge.platforms.join('-')} className="mt-1 text-charcoal-300">
                      {merge.platforms.join(' + ')}: {merge.publicReason}
                    </p>
                  ))}
                </div>
              ) : null}
              <div>
                <h3 className="mb-2 text-sm font-semibold text-charcoal-300">
                  Inscritos ({division.entrants.length})
                </h3>
                <ul className="grid gap-2 sm:grid-cols-2" aria-label={`Inscritos em ${division.name}`}>
                  {division.entrants.map((entrant) => (
                    <li
                      key={entrant.participantId}
                      className="flex min-w-0 items-center gap-3 rounded-lg bg-charcoal-900 px-3 py-2 text-sm"
                    >
                      <span className="flex min-w-0 flex-1" data-testid="entrant-name">
                        {clubs ? (
                          <Link
                            to="/times/$teamId"
                            params={{ teamId: entrant.participantId }}
                            className="min-w-0 hover:text-gold-300"
                          >
                            <PlayerChip person={personOf(entrant.participantId)} size="sm" />
                          </Link>
                        ) : (
                          <PlayerChip person={personOf(entrant.participantId)} size="sm" />
                        )}
                      </span>
                      <span
                        className="min-w-0 max-w-[55%] truncate text-right text-xs text-charcoal-400"
                        title={entrantDetail(entrant)}
                      >
                        {entrantDetail(entrant)}
                      </span>
                    </li>
                  ))}
                </ul>
              </div>
            </Card>
          ))}
        </div>
        <Card className="h-fit">
          <h2 className="font-display text-lg font-semibold">Regras do motor</h2>
          <dl className="mt-3 space-y-2 text-sm">
            <div className="flex justify-between gap-4">
              <dt className="text-charcoal-400">Vitória / empate / derrota</dt>
              <dd>
                {current.rules.pointsWin} / {current.rules.pointsDraw} / {current.rules.pointsLoss}
              </dd>
            </div>
            <div className="flex justify-between gap-4">
              <dt className="text-charcoal-400">WO</dt>
              <dd>
                {current.rules.walkoverWinnerGoals}×{current.rules.walkoverLoserGoals}
              </dd>
            </div>
            <div className="flex justify-between gap-4" data-testid="event-type">
              <dt className="text-charcoal-400">Evento</dt>
              <dd>{eventTypeLabels[schedule.eventType]}</dd>
            </div>
            <div className="flex justify-between gap-4">
              <dt className="text-charcoal-400">Tolerância de atraso</dt>
              <dd>{schedule.toleranceMinutes} min</dd>
            </div>
            {schedule.eventType === 'ShortTournament' ? (
              <div className="flex justify-between gap-4">
                <dt className="text-charcoal-400">Intervalo entre partidas</dt>
                <dd>{schedule.matchMinutes} min</dd>
              </div>
            ) : null}
          </dl>
          {clubs ? (
            <div data-testid="clubs-rules">
              <h3 className="mt-4 text-sm font-semibold text-charcoal-300">Elencos (Clubs)</h3>
              <ul className="mt-2 list-disc space-y-1 pl-5 text-sm">
                {clubsRuleLines(current.clubsRules).map((line) => (
                  <li key={line}>{line}</li>
                ))}
                <li>
                  {schedule.eventType === 'ShortTournament'
                    ? 'Inscrição no elenco até o início do evento.'
                    : `Inscrição no elenco até ${String(schedule.rosterDeadlineHours)} h antes de cada partida.`}
                </li>
              </ul>
            </div>
          ) : null}
          {ultimateTeam ? (
            <div data-testid="squad-rules">
              <h3 className="mt-4 text-sm font-semibold text-charcoal-300">Elenco (Ultimate Team)</h3>
              <ul className="mt-2 list-disc space-y-1 pl-5 text-sm">
                {squadRuleLines(current.squadRules).map((line) => (
                  <li key={line}>{line}</li>
                ))}
              </ul>
            </div>
          ) : null}
          <h3 className="mt-4 text-sm font-semibold text-charcoal-300">Desempate (nesta ordem)</h3>
          <ol className="mt-2 list-decimal space-y-1 pl-5 text-sm">
            {current.rules.tieBreakers.map((criterion) => (
              <li key={criterion}>{tieBreakerLabels[criterion]}</li>
            ))}
          </ol>
          {current.rulesHash && current.frozenAt ? (
            <p className="mt-4 break-all text-xs text-charcoal-400">
              Regras congeladas em {dateFormatter.format(new Date(current.frozenAt))}. Versão:{' '}
              <code className="font-mono text-gold-300" data-testid="rules-hash">
                {current.rulesHash.slice(0, 16)}
              </code>
            </p>
          ) : (
            <p className="mt-4 text-xs text-charcoal-400">
              As regras ainda podem mudar até o fim das inscrições.
            </p>
          )}
        </Card>
      </div>
      {clubs && individual ? <IndividualHighlights individual={individual} personOf={personOf} /> : null}
    </>
  );
}
