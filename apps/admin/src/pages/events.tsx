import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Archive, ArchiveRestore, CalendarPlus, Copy, Pencil, Plus, Trophy, Unlink } from 'lucide-react';
import { competitionRoleLabels, eventKindLabels, modalityLabels } from '@griffy/contracts';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  Field,
  Hint,
  PageHeader,
  Select,
  TextArea,
  TextInput,
} from '@griffy/ui';
import { apiFetch, fieldError, isFeatureOn } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { useSeasons } from '../queries';
import {
  clubPoolLabels,
  seasonStatusLabels,
  type ClubPoolMode,
  type CompetitionRole,
  type EventCompetition,
  type LeagueEvent,
  type NextEditionResult,
  type SeasonSummary,
} from '../types';
import { DistributionSection } from './distribution';
import { FinalSection } from './final';

const eventsKey = ['events'] as const;

/**
 * MVP 3 E1 (D20, ADR-008): events group championships. Each championship keeps its own table, matches, statistics,
 * regulation and draw; the event only puts them side by side. Behind the "events" flag (ADR-010).
 */
export function EventsPage({ page }: { page: AdminPage }) {
  const [creating, setCreating] = useState(false);
  const [showArchived, setShowArchived] = useState(false);
  const events = useQuery({
    queryKey: eventsKey,
    queryFn: () => apiFetch<LeagueEvent[]>('/api/events'),
    enabled: isFeatureOn('events'),
  });
  const seasons = useSeasons();

  if (!isFeatureOn('events')) {
    return (
      <>
        <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
        <EmptyState
          title="Eventos desligados"
          description="Esta funcionalidade ainda está desligada na configuração da API (Features:Events)."
        />
      </>
    );
  }

  const list = (events.data ?? []).filter((e) => showArchived || !e.isArchived);
  // Standalone events of a single championship are the championship itself: they only appear when grouped.
  const grouped = list.filter((e) => e.competitions.length !== 1 || e.kind !== 'Standalone');

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <Button onClick={() => setCreating(true)}>
          <Plus aria-hidden="true" className="size-4" /> Novo evento
        </Button>
        <label className="flex items-center gap-2 text-sm text-charcoal-300">
          <input type="checkbox" checked={showArchived} onChange={(e) => setShowArchived(e.target.checked)} />
          Mostrar arquivados
        </label>
      </div>
      <Hint label="Como funciona">
        Campeonato criado sozinho já é um evento avulso. Crie um evento para colocar duas ou mais chaves lado
        a lado: cada chave continua com tabela, jogos e estatísticas próprios.
      </Hint>
      {events.isPending || seasons.isPending ? <Loading what="eventos" /> : null}
      {events.isError ? <ErrorMessage error={events.error} /> : null}
      {events.isSuccess && grouped.length === 0 ? (
        <EmptyState
          title={page.emptyTitle}
          description="Crie um evento e adicione os campeonatos que acontecem juntos."
        />
      ) : null}
      <div className="mt-4 flex flex-col gap-4">
        {grouped.map((e) => (
          <EventCard key={e.id} event={e} seasons={seasons.data ?? []} />
        ))}
      </div>
      {creating ? <EventForm event={null} onClose={() => setCreating(false)} /> : null}
    </>
  );
}

function EventCard({ event, seasons }: { event: LeagueEvent; seasons: SeasonSummary[] }) {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState(false);
  const [adding, setAdding] = useState<'existing' | 'parallel' | 'final' | null>(null);
  const hasFinal = event.competitions.some((c) => c.role === 'Final' && !c.isArchived);
  const series = event.competitions.filter((c) => c.role === 'Division' && !c.isArchived);
  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: eventsKey });
    await queryClient.invalidateQueries({ queryKey: ['seasons'] });
  };
  const detach = useMutation({
    meta: { success: 'saved' },
    mutationFn: (seasonId: string) =>
      apiFetch<LeagueEvent>(`/api/events/${event.id}/competitions/${seasonId}`, { method: 'DELETE' }),
    onSuccess: refresh,
  });
  const archive = useMutation({
    meta: { success: 'saved' },
    mutationFn: (value: boolean) =>
      apiFetch<LeagueEvent>(`/api/events/${event.id}/archive`, { method: 'POST', json: { archive: value } }),
    onSuccess: refresh,
  });

  return (
    <Card className="flex flex-col gap-3" data-testid="event-card">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <p className="font-display text-lg font-semibold">{event.name}</p>
          {event.description ? <p className="text-sm text-charcoal-300">{event.description}</p> : null}
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Badge>{eventKindLabels[event.kind]}</Badge>
          {event.competitions.some((c) => c.modality === 'RealClubs') && event.competitions.length > 1 ? (
            <Badge>Pool {clubPoolLabels[event.clubPool].split(' — ')[0]?.toLowerCase()}</Badge>
          ) : null}
          {event.isArchived ? <Badge>Arquivado</Badge> : null}
          <Button variant="outline" onClick={() => setEditing(true)}>
            <Pencil aria-hidden="true" className="size-4" /> Editar
          </Button>
          <Button
            variant="ghost"
            onClick={() => archive.mutate(!event.isArchived)}
            disabled={archive.isPending}
          >
            {event.isArchived ? (
              <>
                <ArchiveRestore aria-hidden="true" className="size-4" /> Restaurar
              </>
            ) : (
              <>
                <Archive aria-hidden="true" className="size-4" /> Arquivar
              </>
            )}
          </Button>
        </div>
      </div>

      {event.competitions.length === 0 ? (
        <p className="text-sm text-charcoal-400">Nenhum campeonato neste evento ainda.</p>
      ) : (
        <ul className="flex flex-col divide-y divide-charcoal-800 rounded-lg border border-charcoal-800">
          {event.competitions.map((c) => (
            <li key={c.seasonId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
              <div>
                <p className="font-medium">
                  {c.name} <span className="text-charcoal-400">· {c.edition}</span>
                </p>
                <p className="text-xs text-charcoal-400">
                  {competitionRoleLabels[c.role]} · {modalityLabels[c.modality]} ·{' '}
                  {seasonStatusLabels[c.status]} · {c.registrations} inscritos
                  {c.isArchived ? ' · arquivado' : ''}
                </p>
              </div>
              {event.competitions.length > 1 && !event.isArchived ? (
                <div className="flex flex-wrap items-center gap-2">
                  <RoleSelect event={event} competition={c} />
                  <Button
                    variant="ghost"
                    aria-label={`Tirar ${c.name} do evento`}
                    onClick={() => detach.mutate(c.seasonId)}
                    disabled={detach.isPending}
                  >
                    <Unlink aria-hidden="true" className="size-4" /> Tirar do evento
                  </Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      <ErrorMessage error={detach.error ?? archive.error} />
      {!event.isArchived && event.competitions.length > 1 ? <DistributionSection event={event} /> : null}
      {!event.isArchived && hasFinal ? <FinalSection event={event} /> : null}
      {!event.isArchived && series.length > 1 ? <SeriesSection event={event} /> : null}

      {!event.isArchived ? (
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" onClick={() => setAdding('existing')}>
            <Plus aria-hidden="true" className="size-4" /> Adicionar campeonato
          </Button>
          {event.competitions.length > 0 ? (
            <Button variant="outline" onClick={() => setAdding('parallel')}>
              <Copy aria-hidden="true" className="size-4" /> Nova chave paralela
            </Button>
          ) : null}
          {event.competitions.length > 0 && !hasFinal ? (
            <Button variant="outline" onClick={() => setAdding('final')}>
              <Trophy aria-hidden="true" className="size-4" /> Nova final
            </Button>
          ) : null}
        </div>
      ) : null}

      {editing ? <EventForm event={event} onClose={() => setEditing(false)} /> : null}
      {adding === 'existing' ? (
        <AttachForm event={event} seasons={seasons} onClose={() => setAdding(null)} />
      ) : null}
      {adding === 'parallel' || adding === 'final' ? (
        <ParallelForm event={event} final={adding === 'final'} onClose={() => setAdding(null)} />
      ) : null}
    </Card>
  );
}

function EventForm({ event, onClose }: { event: LeagueEvent | null; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [name, setName] = useState(event?.name ?? '');
  const [description, setDescription] = useState(event?.description ?? '');
  const [clubPool, setClubPool] = useState<ClubPoolMode>(event?.clubPool ?? 'Separate');
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => {
      const json = { name, description: description.trim() || null, clubPool };
      return event
        ? apiFetch<LeagueEvent>(`/api/events/${event.id}`, { method: 'PUT', json })
        : apiFetch<LeagueEvent>('/api/events', { method: 'POST', json });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: eventsKey });
      onClose();
    },
  });
  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    save.mutate();
  };
  return (
    <Panel title={event ? `Editar ${event.name}` : 'Novo evento'} onClose={onClose}>
      <form className="flex flex-col gap-4" onSubmit={onSubmit} noValidate>
        <Field label="Nome do evento" htmlFor="ev-name" error={fieldError(save.error, 'name')}>
          <TextInput
            id="ev-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Griffy Cup Dezembro"
          />
        </Field>
        <Field
          label="Descrição (opcional)"
          htmlFor="ev-description"
          error={fieldError(save.error, 'description')}
        >
          <TextArea
            id="ev-description"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            rows={3}
          />
        </Field>
        <Field
          label="Pool de clubes das chaves (Clubes reais)"
          htmlFor="ev-pool"
          error={fieldError(save.error, 'clubPool')}
        >
          <Select id="ev-pool" value={clubPool} onChange={(e) => setClubPool(e.target.value as ClubPoolMode)}>
            {(Object.keys(clubPoolLabels) as ClubPoolMode[]).map((m) => (
              <option key={m} value={m}>
                {clubPoolLabels[m]}
              </option>
            ))}
          </Select>
        </Field>
        <p className="text-xs text-charcoal-400">
          Compartilhado: sorteie primeiro a chave com mais inscritos; ela define os clubes de todas.
          Escalonado: defina as estrelas máximas de cada chave; se faltar clube, desce meia estrela. Não muda
          depois do primeiro sorteio oficial.
        </p>
        <ErrorMessage error={save.error} />
        <div className="flex justify-end">
          <Button type="submit" disabled={save.isPending}>
            Salvar
          </Button>
        </div>
      </form>
    </Panel>
  );
}

function AttachForm({
  event,
  seasons,
  onClose,
}: {
  event: LeagueEvent;
  seasons: SeasonSummary[];
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const candidates = seasons.filter((s) => !s.isArchived && s.eventId !== event.id);
  const [seasonId, setSeasonId] = useState(candidates[0]?.id ?? '');
  const attach = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<LeagueEvent>(`/api/events/${event.id}/competitions`, { method: 'POST', json: { seasonId } }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: eventsKey });
      await queryClient.invalidateQueries({ queryKey: ['seasons'] });
      onClose();
    },
  });
  return (
    <Panel title={`Adicionar campeonato a ${event.name}`} onClose={onClose}>
      {candidates.length === 0 ? (
        <EmptyState
          title="Nenhum campeonato disponível"
          description="Crie o campeonato em Campeonatos ou use “Nova chave paralela” para copiar a configuração."
        />
      ) : (
        <form
          className="flex flex-col gap-4"
          onSubmit={(e) => {
            e.preventDefault();
            attach.mutate();
          }}
          noValidate
        >
          <Field label="Campeonato" htmlFor="ev-attach" error={fieldError(attach.error, 'seasonId')}>
            <Select id="ev-attach" value={seasonId} onChange={(e) => setSeasonId(e.target.value)}>
              {candidates.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name} · {s.edition} ({modalityLabels[s.modality]})
                </option>
              ))}
            </Select>
          </Field>
          <p className="text-xs text-charcoal-400">
            O campeonato vira uma chave paralela deste evento. Tabela, jogos e estatísticas não mudam.
          </p>
          <ErrorMessage error={attach.error} />
          <div className="flex justify-end">
            <Button type="submit" disabled={attach.isPending || !seasonId}>
              Adicionar
            </Button>
          </div>
        </form>
      )}
    </Panel>
  );
}

function ParallelForm({
  event,
  final,
  onClose,
}: {
  event: LeagueEvent;
  final: boolean;
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const sources = event.competitions.filter((c) => !c.isArchived && c.role !== 'Final');
  const [sourceSeasonId, setSource] = useState(sources[0]?.seasonId ?? '');
  const [name, setName] = useState('');
  const [edition, setEdition] = useState(sources[0]?.edition ?? '');
  const create = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<LeagueEvent>(`/api/events/${event.id}/${final ? 'final' : 'parallels'}`, {
        method: 'POST',
        json: { sourceSeasonId, name, edition },
      }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: eventsKey });
      await queryClient.invalidateQueries({ queryKey: ['seasons'] });
      onClose();
    },
  });
  return (
    <Panel title={final ? 'Nova final' : 'Nova chave paralela'} onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          create.mutate();
        }}
        noValidate
      >
        <Field label="Copiar a configuração de" htmlFor="ev-source">
          <Select id="ev-source" value={sourceSeasonId} onChange={(e) => setSource(e.target.value)}>
            {sources.map((c) => (
              <option key={c.seasonId} value={c.seasonId}>
                {c.name} · {c.edition}
              </option>
            ))}
          </Select>
        </Field>
        <Field
          label={final ? 'Nome da final' : 'Nome da nova chave'}
          htmlFor="ev-par-name"
          error={fieldError(create.error, 'name')}
        >
          <TextInput
            id="ev-par-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder={final ? 'Griffy Cup — Final' : 'Griffy Cup — Chave B'}
          />
        </Field>
        <Field label="Edição" htmlFor="ev-par-edition" error={fieldError(create.error, 'edition')}>
          <TextInput id="ev-par-edition" value={edition} onChange={(e) => setEdition(e.target.value)} />
        </Field>
        <p className="text-xs text-charcoal-400">
          Copia versão do jogo, modalidade, formato, regras, horários e divisões. Participantes, clubes e
          resultados nunca são copiados.
          {final
            ? ' Os finalistas entram sozinhos pelas vagas quando as chaves encerram (padrão: o campeão de cada uma).'
            : ''}
        </p>
        <ErrorMessage error={create.error} />
        <div className="flex justify-end">
          <Button type="submit" disabled={create.isPending || !sourceSeasonId}>
            {final ? 'Criar final' : 'Criar chave'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}

const seriesNames = ['Série A', 'Série B', 'Série C', 'Série D', 'Série E'];

/** E4: role of a competition in its event; a series carries its level (Série A = 1). */
function RoleSelect({ event, competition }: { event: LeagueEvent; competition: EventCompetition }) {
  const queryClient = useQueryClient();
  const value = competition.role === 'Division' ? `Division:${competition.level ?? 1}` : competition.role;
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: (next: string) => {
      const [role, level] = next.split(':');
      return apiFetch<LeagueEvent>(`/api/events/${event.id}/competitions/${competition.seasonId}/role`, {
        method: 'PUT',
        json: { role: role as CompetitionRole, level: level ? Number(level) : null },
      });
    },
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: eventsKey });
      await queryClient.invalidateQueries({ queryKey: ['event-final', event.id] });
    },
  });
  return (
    <>
      <Select
        aria-label={`Papel de ${competition.name}`}
        value={value}
        onChange={(e) => save.mutate(e.target.value)}
        disabled={save.isPending}
      >
        {competition.role === 'Main' ? <option value="Main">Principal</option> : null}
        <option value="Parallel">Chave paralela</option>
        {seriesNames.map((name, i) => (
          <option key={name} value={`Division:${i + 1}`}>
            {name}
          </option>
        ))}
        <option value="Final">Final</option>
      </Select>
      <ErrorMessage error={save.error} />
    </>
  );
}

/** E4: promotion and relegation between series, and the next edition of the event with players moved. */
function SeriesSection({ event }: { event: LeagueEvent }) {
  const queryClient = useQueryClient();
  const [promotion, setPromotion] = useState(String(event.promotion));
  const [relegation, setRelegation] = useState(String(event.relegation));
  const [name, setName] = useState(event.name);
  const [edition, setEdition] = useState('');
  const [warnings, setWarnings] = useState<string[]>([]);
  const savePromotion = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<LeagueEvent>(`/api/events/${event.id}/promotion`, {
        method: 'PUT',
        json: { promotion: Number(promotion), relegation: Number(relegation) },
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: eventsKey }),
  });
  const next = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<NextEditionResult>(`/api/events/${event.id}/next-edition`, {
        method: 'POST',
        json: { name, edition },
      }),
    onSuccess: async (result) => {
      setWarnings(result.warnings);
      await queryClient.invalidateQueries({ queryKey: eventsKey });
      await queryClient.invalidateQueries({ queryKey: ['seasons'] });
    },
  });
  return (
    <section
      className="flex flex-col gap-3 rounded-lg border border-charcoal-800 p-3 text-sm"
      data-testid="series-section"
    >
      <p className="font-display font-semibold">Acesso e rebaixamento</p>
      <form
        className="flex flex-wrap items-end gap-2"
        onSubmit={(e) => {
          e.preventDefault();
          savePromotion.mutate();
        }}
        noValidate
      >
        <Field
          label="Sobem por série"
          htmlFor={`ev-up-${event.id}`}
          error={fieldError(savePromotion.error, 'promotion')}
        >
          <TextInput
            id={`ev-up-${event.id}`}
            type="number"
            min={0}
            max={16}
            value={promotion}
            onChange={(e) => setPromotion(e.target.value)}
          />
        </Field>
        <Field
          label="Caem por série"
          htmlFor={`ev-down-${event.id}`}
          error={fieldError(savePromotion.error, 'relegation')}
        >
          <TextInput
            id={`ev-down-${event.id}`}
            type="number"
            min={0}
            max={16}
            value={relegation}
            onChange={(e) => setRelegation(e.target.value)}
          />
        </Field>
        <Button type="submit" variant="outline" disabled={savePromotion.isPending}>
          Salvar
        </Button>
      </form>
      <form
        className="flex flex-wrap items-end gap-2"
        onSubmit={(e) => {
          e.preventDefault();
          next.mutate();
        }}
        noValidate
      >
        <Field
          label="Nome da próxima edição"
          htmlFor={`ev-next-name-${event.id}`}
          error={fieldError(next.error, 'name')}
        >
          <TextInput id={`ev-next-name-${event.id}`} value={name} onChange={(e) => setName(e.target.value)} />
        </Field>
        <Field
          label="Edição"
          htmlFor={`ev-next-edition-${event.id}`}
          error={fieldError(next.error, 'edition')}
        >
          <TextInput
            id={`ev-next-edition-${event.id}`}
            value={edition}
            onChange={(e) => setEdition(e.target.value)}
          />
        </Field>
        <Button type="submit" disabled={next.isPending}>
          <CalendarPlus aria-hidden="true" className="size-4" /> Criar próxima edição
        </Button>
      </form>
      <Hint label="Como funciona">
        Exige todas as séries encerradas. A nova edição nasce em rascunho: confira os inscritos antes de
        abrir.
      </Hint>
      {warnings.length > 0 ? (
        <ul className="rounded-lg border border-warning/50 bg-warning/10 p-3 text-warning">
          {warnings.map((w) => (
            <li key={w}>{w}</li>
          ))}
        </ul>
      ) : null}
      <ErrorMessage error={savePromotion.error ?? next.error} />
    </section>
  );
}
