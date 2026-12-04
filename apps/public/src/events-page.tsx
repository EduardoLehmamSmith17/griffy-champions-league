import { useMemo, useState } from 'react';
import { Link, useParams } from '@tanstack/react-router';
import { ArrowLeft, Radio } from 'lucide-react';
import {
  eventKindLabels,
  modalityLabels,
  seasonModality,
  seasonStatusLabels,
  type Modality,
  type PublicEvent,
  type PublicMatch,
  type PublicSeason,
} from '@griffy/contracts';
import { Badge, BracketTree, Card, EmptyState, Field, PageHeader, Select } from '@griffy/ui';
import { AgendaList } from './agenda';
import { useEvents, useManifest, useMatches, useNames, usePeople, useSeasons } from './data';
import {
  agenda,
  eventPeriod,
  eventStatus,
  eventStatusLabels,
  matchesOfDay,
  orderedCompetitions,
  roleLabel,
  type EventStatus,
} from './event-utils';
import type { PublicPage } from './navigation';

const day = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

function Loading({ what }: { what: string }) {
  return (
    <p className="text-sm text-charcoal-300" role="status">
      Carregando {what}…
    </p>
  );
}

/** Everything the event pages need, joined once: each event with its published championships and matches. */
function useEventData() {
  const manifest = useManifest();
  const events = useEvents();
  const seasons = useSeasons();
  const matches = useMatches();
  const pending = manifest.isPending || events.isPending || seasons.isPending || matches.isPending;
  const failed = events.isError || seasons.isError || matches.isError;
  const rows = useMemo(() => {
    const byId = new Map((seasons.data?.seasons ?? []).map((s) => [s.id, s]));
    const allMatches = matches.data?.matches ?? [];
    return (events.data?.events ?? []).map((event) => {
      const competitions = event.competitions
        .map((c) => byId.get(c.seasonId))
        .filter((s): s is PublicSeason => s !== undefined);
      const ids = new Set(competitions.map((s) => s.id));
      const games = allMatches.filter((m) => ids.has(m.seasonId));
      return {
        event,
        competitions,
        matches: games,
        status: eventStatus(competitions),
        period: eventPeriod(games),
        modalities: [...new Set(competitions.map(seasonModality))],
        platforms: [
          ...new Set(
            competitions.flatMap((s) => s.divisions.flatMap((d) => d.entrants.map((e) => e.platform))),
          ),
        ].sort(),
      };
    });
  }, [events.data, seasons.data, matches.data]);
  return {
    pending,
    failed,
    rows,
    seasons: seasons.data?.seasons ?? [],
    matches: matches.data?.matches ?? [],
  };
}

type EventRow = ReturnType<typeof useEventData>['rows'][number];

/** D25: hub of events with filters by status, modality, platform and period. */
export function EventsHubPage({ page }: { page: PublicPage }) {
  const { pending, failed, rows } = useEventData();
  const [status, setStatus] = useState<EventStatus | ''>('');
  const [modality, setModality] = useState<Modality | ''>('');
  const [platform, setPlatform] = useState('');
  const [year, setYear] = useState('');

  if (pending)
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <Loading what="eventos" />
      </>
    );

  const platforms = [...new Set(rows.flatMap((r) => r.platforms))].sort();
  const years = [
    ...new Set(rows.flatMap((r) => (r.period ? [r.period.from.slice(0, 4), r.period.to.slice(0, 4)] : []))),
  ].sort((a, b) => b.localeCompare(a));
  const shown = rows.filter(
    (r) =>
      (!status || r.status === status) &&
      (!modality || r.modalities.includes(modality)) &&
      (!platform || r.platforms.includes(platform)) &&
      (!year || (r.period !== null && r.period.from.slice(0, 4) <= year && r.period.to.slice(0, 4) >= year)),
  );
  const order: Record<EventStatus, number> = { live: 0, registration: 1, finished: 2 };
  shown.sort((a, b) => order[a.status] - order[b.status]);

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      {rows.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={failed ? 'Não foi possível carregar os eventos' : page.emptyTitle}
          description="Os eventos aparecem aqui quando o organizador abre as inscrições."
        />
      ) : (
        <>
          <form className="mb-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4" aria-label="Filtros de eventos">
            <Field label="Situação" htmlFor="ev-status">
              <Select
                id="ev-status"
                value={status}
                onChange={(e) => setStatus(e.target.value as EventStatus | '')}
              >
                <option value="">Todas</option>
                {(Object.keys(eventStatusLabels) as EventStatus[]).map((s) => (
                  <option key={s} value={s}>
                    {eventStatusLabels[s]}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Modalidade" htmlFor="ev-modality">
              <Select
                id="ev-modality"
                value={modality}
                onChange={(e) => setModality(e.target.value as Modality | '')}
              >
                <option value="">Todas</option>
                {(Object.keys(modalityLabels) as Modality[]).map((m) => (
                  <option key={m} value={m}>
                    {modalityLabels[m]}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Plataforma" htmlFor="ev-platform">
              <Select id="ev-platform" value={platform} onChange={(e) => setPlatform(e.target.value)}>
                <option value="">Todas</option>
                {platforms.map((p) => (
                  <option key={p} value={p}>
                    {p}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label="Período" htmlFor="ev-year">
              <Select id="ev-year" value={year} onChange={(e) => setYear(e.target.value)}>
                <option value="">Qualquer</option>
                {years.map((y) => (
                  <option key={y} value={y}>
                    {y}
                  </option>
                ))}
              </Select>
            </Field>
          </form>
          {shown.length === 0 ? (
            <EmptyState title="Nenhum evento com estes filtros" description="Mude ou limpe os filtros." />
          ) : (
            <ul className="grid gap-4 md:grid-cols-2" aria-label="Eventos">
              {shown.map((row) => (
                <li key={row.event.id}>
                  <EventCard row={row} />
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </>
  );
}

function EventCard({ row }: { row: EventRow }) {
  return (
    <Card className="flex h-full flex-col gap-2" data-testid="event-card">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <Link
          to="/eventos/$eventId"
          params={{ eventId: row.event.id }}
          className="font-display text-lg font-semibold hover:text-gold-300"
        >
          {row.event.name}
        </Link>
        <Badge className={row.status === 'live' ? 'border-gold-600 text-gold-300' : ''}>
          {eventStatusLabels[row.status]}
        </Badge>
      </div>
      <p className="text-xs text-charcoal-400">
        {eventKindLabels[row.event.kind]} · {row.competitions.length} campeonato(s) ·{' '}
        {row.modalities.map((m) => modalityLabels[m]).join(', ')}
        {row.period ? ` · ${day(row.period.from)} a ${day(row.period.to)}` : ''}
      </p>
      {row.event.description ? <p className="text-sm text-charcoal-300">{row.event.description}</p> : null}
    </Card>
  );
}

/** D25: one event: overview, its competitions, the final, the unified agenda and the event numbers. */
export function EventPage() {
  const { eventId } = useParams({ strict: false });
  const { pending, rows, seasons } = useEventData();
  const personOf = usePeople();
  if (pending) return <Loading what="evento" />;
  const row = rows.find((r) => r.event.id === eventId);
  if (!row) {
    return (
      <>
        <PageHeader title="Evento não encontrado" />
        <EmptyState title="Este evento não está publicado" description="Volte para a lista de eventos." />
      </>
    );
  }

  const { event, competitions, matches } = row;
  const seasonById = new Map(competitions.map((s) => [s.id, s]));
  const { upcoming, recent } = agenda(matches, 15);
  const played = matches.filter((m) => m.homeGoals !== null && m.state !== 'Voided');
  const goals = played.reduce((sum, m) => sum + (m.homeGoals ?? 0) + (m.awayGoals ?? 0), 0);
  const entrants = new Set(
    competitions.flatMap((s) => s.divisions.flatMap((d) => d.entrants.map((e) => e.participantId))),
  );
  const finalSeason = event.final ? seasonById.get(event.final.seasonId) : undefined;

  return (
    <>
      <BackLink to="/eventos" label="Eventos" />
      <PageHeader
        eyebrow={eventKindLabels[event.kind]}
        title={event.name}
        {...(event.description ? { description: event.description } : {})}
      />
      <div className="mb-6 flex flex-wrap gap-2">
        <Badge>{eventStatusLabels[row.status]}</Badge>
        {row.period ? (
          <Badge>
            {day(row.period.from)} a {day(row.period.to)}
          </Badge>
        ) : null}
        {event.promotion > 0 || event.relegation > 0 ? (
          <Badge>
            Sobem {event.promotion} · caem {event.relegation} por série
          </Badge>
        ) : null}
      </div>

      <section className="mb-6" aria-labelledby="ev-competitions">
        <h2 id="ev-competitions" className="mb-3 font-display text-xl font-semibold">
          Campeonatos
        </h2>
        <ul className="grid gap-3 md:grid-cols-2">
          {orderedCompetitions(event).map((c) => {
            const season = seasonById.get(c.seasonId);
            if (!season) return null;
            return (
              <li key={c.seasonId}>
                <Card className="flex flex-col gap-1" data-testid="event-competition">
                  <p className="text-xs uppercase tracking-wider text-gold-500">{roleLabel(c)}</p>
                  <Link
                    to="/campeonatos/$seasonId"
                    params={{ seasonId: season.id }}
                    className="font-display text-lg font-semibold hover:text-gold-300"
                  >
                    {season.name} · {season.edition}
                  </Link>
                  <p className="text-xs text-charcoal-400">
                    {modalityLabels[seasonModality(season)]} · {seasonStatusLabels[season.status]} ·{' '}
                    {season.divisions.reduce((n, d) => n + d.entrants.length, 0)} inscritos
                  </p>
                </Card>
              </li>
            );
          })}
        </ul>
      </section>

      {event.final ? <FinalSlots event={event} seasons={seasons} /> : null}
      {finalSeason?.divisions.some((d) => d.bracket.length > 0) ? (
        <section className="mb-6 flex flex-col gap-3">
          <h2 className="font-display text-xl font-semibold">Chaveamento da final</h2>
          {finalSeason.divisions.map((d) =>
            d.bracket.length > 0 ? <BracketTree key={d.id} ties={d.bracket} personOf={personOf} /> : null,
          )}
        </section>
      ) : null}

      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <h2 className="mb-2 font-display text-lg font-semibold">Próximos jogos</h2>
          <AgendaList
            matches={upcoming}
            seasons={competitions}
            label="Próximos jogos do evento"
            empty="Nenhum jogo marcado."
          />
        </Card>
        <Card>
          <h2 className="mb-2 font-display text-lg font-semibold">Últimos resultados</h2>
          <AgendaList
            matches={recent}
            seasons={competitions}
            label="Últimos resultados do evento"
            empty="Nenhum resultado ainda."
          />
        </Card>
      </div>

      <Card className="mt-4">
        <h2 className="font-display text-lg font-semibold">Números do evento</h2>
        <dl className="mt-3 grid grid-cols-2 gap-3 text-sm sm:grid-cols-4" data-testid="event-numbers">
          {(
            [
              ['Campeonatos', competitions.length],
              ['Participantes', entrants.size],
              ['Jogos disputados', played.length],
              ['Gols', goals],
            ] as const
          ).map(([label, value]) => (
            <div key={label} className="rounded-lg bg-charcoal-900 px-3 py-2">
              <dt className="text-xs text-charcoal-400">{label}</dt>
              <dd className="font-display text-xl font-bold text-gold-300">{value}</dd>
            </div>
          ))}
        </dl>
        <div className="mt-3 flex flex-wrap gap-3 text-sm" data-testid="event-rankings">
          {row.modalities.map((m) => (
            <a
              key={m}
              href={`/rankings?evento=${encodeURIComponent(row.event.id)}&categoria=${m}`}
              className="text-gold-300 hover:underline"
            >
              Rankings do evento · {modalityLabels[m]}
            </a>
          ))}
        </div>
      </Card>
    </>
  );
}

function FinalSlots({ event, seasons }: { event: PublicEvent; seasons: readonly PublicSeason[] }) {
  const nameOf = useNames();
  const final = event.final;
  if (!final) return null;
  const seasonName = (id: string | null) => {
    const s = seasons.find((x) => x.id === id);
    return s ? `${s.name} · ${s.edition}` : 'chave';
  };
  return (
    <section className="mb-6" aria-labelledby="ev-final">
      <div className="mb-3 flex flex-wrap items-center gap-2">
        <h2 id="ev-final" className="font-display text-xl font-semibold">
          Vagas da final
        </h2>
        <Badge>{final.complete ? 'Todas definidas' : 'Em definição'}</Badge>
      </div>
      <Card>
        <ul className="flex flex-col divide-y divide-charcoal-800" data-testid="final-slots">
          {final.slots.map((slot) => (
            <li
              key={`${slot.kind}-${slot.sourceSeasonId ?? ''}-${String(slot.number)}`}
              className="flex flex-wrap items-center justify-between gap-2 py-2 text-sm"
            >
              <span className="text-charcoal-400">
                {slot.kind === 'Invite'
                  ? `Convite ${String(slot.number)}`
                  : slot.kind === 'Best'
                    ? `Melhor campanha ${String(slot.number)}`
                    : `${String(slot.number)}º · ${seasonName(slot.sourceSeasonId)}`}
              </span>
              <span className="font-medium">
                {slot.participantId ? (
                  nameOf(slot.participantId)
                ) : (
                  <span className="text-charcoal-400">
                    {slot.pending}
                    {slot.tied.length > 1 ? ` (${slot.tied.map(nameOf).join(', ')})` : ''}
                  </span>
                )}
                {slot.substitute ? <Badge className="ml-2">Substituto</Badge> : null}
              </span>
            </li>
          ))}
        </ul>
        {final.decisions.length > 0 ? (
          <div className="mt-3 border-t border-charcoal-800 pt-3 text-sm">
            <p className="text-xs uppercase tracking-wider text-charcoal-400">Registro público</p>
            <ul className="mt-1 flex flex-col gap-1">
              {final.decisions.map((d) => (
                <li
                  key={`${d.participantId}-${d.createdAt}`}
                  className={d.revoked ? 'text-charcoal-500 line-through' : 'text-charcoal-300'}
                >
                  {d.kind === 'Decline'
                    ? `${nameOf(d.participantId)} deixou a vaga`
                    : `${nameOf(d.participantId)} venceu o jogo classificatório`}{' '}
                  — {d.publicNote}
                </li>
              ))}
            </ul>
          </div>
        ) : null}
      </Card>
    </section>
  );
}

/** D25: "Ao vivo agora": every competition in progress and the matches of the day, from every event. */
export function LivePage({ page }: { page: PublicPage }) {
  const { pending, failed, rows, seasons, matches } = useEventData();
  if (pending)
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <Loading what="jogos de hoje" />
      </>
    );
  const live = seasons.filter((s) => s.status === 'InProgress');
  const eventName = new Map(rows.flatMap((r) => r.competitions.map((s) => [s.id, r.event] as const)));
  const today: PublicMatch[] = matchesOfDay(matches, new Date());

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      {live.length === 0 && today.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={failed ? 'Não foi possível carregar os dados' : page.emptyTitle}
          description="Quando um campeonato começar, ele aparece aqui."
        />
      ) : (
        <div className="grid gap-4 lg:grid-cols-[1fr_22rem]">
          <Card>
            <h2 className="mb-2 flex items-center gap-2 font-display text-lg font-semibold">
              <Radio aria-hidden="true" className="size-4 text-gold-300" /> Jogos de hoje
            </h2>
            <AgendaList
              matches={today}
              seasons={seasons}
              label="Jogos de hoje"
              empty="Nenhum jogo com horário marcado para hoje."
            />
          </Card>
          <Card className="h-fit">
            <h2 className="mb-2 font-display text-lg font-semibold">Em andamento</h2>
            <ul className="flex flex-col gap-2 text-sm" aria-label="Campeonatos em andamento">
              {live.map((s) => {
                const event = eventName.get(s.id);
                return (
                  <li key={s.id}>
                    <Link
                      to="/campeonatos/$seasonId"
                      params={{ seasonId: s.id }}
                      className="font-medium hover:text-gold-300"
                    >
                      {s.name} · {s.edition}
                    </Link>
                    {event && event.id !== s.id ? (
                      <span className="block text-xs text-charcoal-400">{event.name}</span>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          </Card>
        </div>
      )}
    </>
  );
}

export function BackLink({
  to,
  label,
  params,
}: {
  to: string;
  label: string;
  params?: Record<string, string>;
}) {
  return (
    <Link
      to={to}
      {...(params ? { params } : {})}
      className="mb-4 inline-flex items-center gap-1 text-sm text-charcoal-300 hover:text-gold-300"
    >
      <ArrowLeft aria-hidden="true" className="size-4" /> {label}
    </Link>
  );
}
