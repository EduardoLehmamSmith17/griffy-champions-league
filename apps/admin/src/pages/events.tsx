import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Archive, ArchiveRestore, Copy, Pencil, Plus, Unlink } from 'lucide-react';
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
  type LeagueEvent,
  type SeasonSummary,
} from '../types';
import { DistributionSection } from './distribution';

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
  const [adding, setAdding] = useState<'existing' | 'parallel' | null>(null);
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
                <Button
                  variant="ghost"
                  aria-label={`Tirar ${c.name} do evento`}
                  onClick={() => detach.mutate(c.seasonId)}
                  disabled={detach.isPending}
                >
                  <Unlink aria-hidden="true" className="size-4" /> Tirar do evento
                </Button>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      <ErrorMessage error={detach.error ?? archive.error} />
      {!event.isArchived && event.competitions.length > 1 ? <DistributionSection event={event} /> : null}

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
        </div>
      ) : null}

      {editing ? <EventForm event={event} onClose={() => setEditing(false)} /> : null}
      {adding === 'existing' ? (
        <AttachForm event={event} seasons={seasons} onClose={() => setAdding(null)} />
      ) : null}
      {adding === 'parallel' ? <ParallelForm event={event} onClose={() => setAdding(null)} /> : null}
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

function ParallelForm({ event, onClose }: { event: LeagueEvent; onClose: () => void }) {
  const queryClient = useQueryClient();
  const sources = event.competitions.filter((c) => !c.isArchived);
  const [sourceSeasonId, setSource] = useState(sources[0]?.seasonId ?? '');
  const [name, setName] = useState('');
  const [edition, setEdition] = useState(sources[0]?.edition ?? '');
  const create = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<LeagueEvent>(`/api/events/${event.id}/parallels`, {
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
    <Panel title="Nova chave paralela" onClose={onClose}>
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
        <Field label="Nome da nova chave" htmlFor="ev-par-name" error={fieldError(create.error, 'name')}>
          <TextInput
            id="ev-par-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Griffy Cup — Chave B"
          />
        </Field>
        <Field label="Edição" htmlFor="ev-par-edition" error={fieldError(create.error, 'edition')}>
          <TextInput id="ev-par-edition" value={edition} onChange={(e) => setEdition(e.target.value)} />
        </Field>
        <p className="text-xs text-charcoal-400">
          Copia versão do jogo, modalidade, formato, regras, horários e divisões. Participantes, clubes e
          resultados nunca são copiados.
        </p>
        <ErrorMessage error={create.error} />
        <div className="flex justify-end">
          <Button type="submit" disabled={create.isPending || !sourceSeasonId}>
            Criar chave
          </Button>
        </div>
      </form>
    </Panel>
  );
}
