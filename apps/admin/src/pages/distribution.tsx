import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, Check, ListOrdered, Shuffle, Trash2, X } from 'lucide-react';
import { Badge, Button, Field, Hint, Select, TextInput } from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage, Panel } from '../components';
import { byRating } from '../rating';
import { useParticipants, usePlatforms, useTeams } from '../queries';
import type { Distribution, DistributionMode, LeagueEvent, Rating } from '../types';

const statusLabels: Record<Distribution['status'], string> = {
  Committed: 'Compromisso publicado',
  Confirmed: 'Confirmada',
  Cancelled: 'Cancelada',
  Superseded: 'Substituída',
};

/** Parallels that can still receive players (the API checks the same and explains what is missing). */
function distributableParallels(event: LeagueEvent) {
  return event.competitions.filter(
    (c) => !c.isArchived && c.role === 'Parallel' && (c.status === 'Draft' || c.status === 'Registration'),
  );
}

/**
 * MVP 3 E3: distributes players between the parallels of an event, verifiable (published in Transparência).
 * Random = commit-reveal draw; zigzag = snake by the order of the list (the organizer's ranking).
 */
export function DistributionSection({ event }: { event: LeagueEvent }) {
  const [open, setOpen] = useState(false);
  const queryClient = useQueryClient();
  const key = ['event-distributions', event.id];
  const distributions = useQuery({
    queryKey: key,
    queryFn: () => apiFetch<Distribution[]>(`/api/events/${event.id}/distributions`),
  });
  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: key });
    await queryClient.invalidateQueries({ queryKey: ['events'] });
    await queryClient.invalidateQueries({ queryKey: ['seasons'] });
  };
  const confirm = useMutation({
    meta: { success: 'saved' },
    mutationFn: (id: string) =>
      apiFetch<Distribution>(`/api/events/${event.id}/distributions/${id}/confirm`, { method: 'POST' }),
    onSuccess: refresh,
  });
  const [cancelling, setCancelling] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const cancel = useMutation({
    meta: { success: 'saved' },
    mutationFn: (id: string) =>
      apiFetch<Distribution>(`/api/events/${event.id}/distributions/${id}/cancel`, {
        method: 'POST',
        json: { reason },
      }),
    onSuccess: async () => {
      setCancelling(null);
      setReason('');
      await refresh();
    },
  });

  const parallels = distributableParallels(event);
  const list = distributions.data ?? [];
  const pending = list.find((d) => d.status === 'Committed');

  return (
    <div className="flex flex-col gap-2" data-testid="distribution-section">
      {parallels.length >= 2 && !pending ? (
        <Button variant="outline" className="self-start" onClick={() => setOpen(true)}>
          <Shuffle aria-hidden="true" className="size-4" /> Distribuir jogadores entre as chaves
        </Button>
      ) : null}
      {list.map((d) => (
        <div
          key={d.id}
          className="rounded-lg border border-charcoal-800 p-3 text-sm"
          data-testid="distribution"
        >
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="font-medium">
              {d.mode === 'random' ? 'Sorteio' : 'Zigue-zague'}
              {d.byPlatform ? ' por plataforma' : ''} · {d.players} jogadores
            </p>
            <Badge>{statusLabels[d.status]}</Badge>
          </div>
          {d.status === 'Committed' ? (
            <>
              <p className="mt-1 break-all font-mono text-xs text-charcoal-400">Compromisso {d.commitment}</p>
              <div className="mt-2 flex flex-wrap gap-2">
                <Button onClick={() => confirm.mutate(d.id)} disabled={confirm.isPending}>
                  <Check aria-hidden="true" className="size-4" /> Confirmar e inscrever
                </Button>
                <Button variant="ghost" onClick={() => setCancelling(d.id)}>
                  <X aria-hidden="true" className="size-4" /> Cancelar
                </Button>
              </div>
              {cancelling === d.id ? (
                <form
                  className="mt-2 flex flex-wrap items-end gap-2"
                  onSubmit={(e) => {
                    e.preventDefault();
                    cancel.mutate(d.id);
                  }}
                  noValidate
                >
                  <Field
                    label="Motivo público"
                    htmlFor={`dist-reason-${d.id}`}
                    error={fieldError(cancel.error, 'reason')}
                  >
                    <TextInput
                      id={`dist-reason-${d.id}`}
                      value={reason}
                      onChange={(e) => setReason(e.target.value)}
                    />
                  </Field>
                  <Button type="submit" variant="outline" disabled={cancel.isPending}>
                    Cancelar distribuição
                  </Button>
                </form>
              ) : null}
            </>
          ) : null}
          {d.status === 'Cancelled' && d.cancelReason ? (
            <p className="mt-1 text-xs text-charcoal-400">Motivo: {d.cancelReason}</p>
          ) : null}
          {d.status === 'Confirmed' ? (
            <div className="mt-2 grid gap-2 md:grid-cols-2">
              {d.targets.map((t) => (
                <div key={t.seasonId}>
                  <p className="text-xs uppercase tracking-wider text-charcoal-400">{t.name}</p>
                  <p className="text-charcoal-300">{t.members.map((m) => m.name).join(', ')}</p>
                </div>
              ))}
            </div>
          ) : null}
        </div>
      ))}
      <ErrorMessage error={confirm.error ?? cancel.error ?? distributions.error} />
      {open ? <DistributionForm event={event} onClose={() => setOpen(false)} onDone={refresh} /> : null}
    </div>
  );
}

interface Pick {
  id: string;
  name: string;
  platformId: string | null;
  platforms: string[];
}

function DistributionForm({
  event,
  onClose,
  onDone,
}: {
  event: LeagueEvent;
  onClose: () => void;
  onDone: () => Promise<void>;
}) {
  const parallels = distributableParallels(event);
  const teamsMode = parallels[0]?.modality === 'Clubs';
  const participants = useParticipants();
  const teams = useTeams();
  const platforms = usePlatforms();
  const platformName = (id: string) => platforms.data?.find((p) => p.id === id)?.name ?? '?';
  const [mode, setMode] = useState<DistributionMode>('random');
  const [byPlatform, setByPlatform] = useState(true);
  const [picked, setPicked] = useState<Pick[]>([]);
  const [candidate, setCandidate] = useState('');
  const modality = parallels[0]?.modality ?? 'RealClubs';
  const ratings = useQuery({
    queryKey: ['ratings', modality],
    queryFn: () => apiFetch<Rating[]>(`/api/ratings/${modality}`),
    enabled: mode === 'zigzag',
  });
  const ratingOf = (id: string) =>
    ratings.data ? (ratings.data.find((r) => r.participantId === id)?.rating ?? 1500) : null;

  const options = useMemo<Pick[]>(() => {
    const list: Pick[] = teamsMode
      ? (teams.data ?? [])
          .filter((t) => !t.isArchived && !t.isDemo)
          .map((t) => ({ id: t.id, name: t.name, platformId: t.platformId, platforms: [t.platformId] }))
      : (participants.data ?? [])
          .filter((p) => !p.isArchived && !p.isDemo)
          .map((p) => ({
            id: p.id,
            name: p.displayName,
            platformId: p.platformIds.length === 1 ? (p.platformIds[0] ?? null) : null,
            platforms: p.platformIds,
          }));
    return list.filter((o) => !picked.some((p) => p.id === o.id));
  }, [teamsMode, teams.data, participants.data, picked]);

  const prepare = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<Distribution>(`/api/events/${event.id}/distributions`, {
        method: 'POST',
        json: {
          mode,
          byPlatform,
          entries: picked.map((p) => ({ competitorId: p.id, platformId: p.platformId })),
        },
      }),
    onSuccess: async () => {
      await onDone();
      onClose();
    },
  });

  const move = (index: number, delta: number) =>
    setPicked((list) => {
      const next = [...list];
      const target = index + delta;
      if (target < 0 || target >= next.length) return list;
      [next[index], next[target]] = [next[target] as Pick, next[index] as Pick];
      return next;
    });

  return (
    <Panel title={`Distribuir jogadores · ${event.name}`} onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          prepare.mutate();
        }}
        noValidate
      >
        <Hint label="Como funciona">
          {`Chaves: ${parallels.map((p) => `${p.name} · ${p.edition}`).join(', ')}. No sorteio, a lista e o compromisso vão para a Transparência antes; o resultado só aparece ao confirmar. No zigue-zague, a ordem da lista é o ranking: 1º na primeira chave, 2º na segunda… e volta.`}
        </Hint>
        <Field label="Modo" htmlFor="dist-mode" error={fieldError(prepare.error, 'mode')}>
          <Select id="dist-mode" value={mode} onChange={(e) => setMode(e.target.value as DistributionMode)}>
            <option value="random">Sorteio verificável</option>
            <option value="zigzag">Zigue-zague pela ordem da lista</option>
          </Select>
        </Field>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={byPlatform} onChange={(e) => setByPlatform(e.target.checked)} />
          Por plataforma: cada plataforma dividida por igual entre as chaves
        </label>
        <div className="flex flex-wrap items-end gap-2">
          <Field label={teamsMode ? 'Adicionar time' : 'Adicionar jogador'} htmlFor="dist-add">
            <Select id="dist-add" value={candidate} onChange={(e) => setCandidate(e.target.value)}>
              <option value="">Escolha…</option>
              {options.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.name}
                </option>
              ))}
            </Select>
          </Field>
          <Button
            type="button"
            variant="outline"
            disabled={!candidate}
            onClick={() => {
              const found = options.find((o) => o.id === candidate);
              if (found) setPicked((list) => [...list, found]);
              setCandidate('');
            }}
          >
            Adicionar
          </Button>
          <Button
            type="button"
            variant="ghost"
            disabled={options.length === 0}
            onClick={() => setPicked((list) => [...list, ...options])}
          >
            Adicionar todos
          </Button>
          {mode === 'zigzag' ? (
            <Button
              type="button"
              variant="outline"
              disabled={picked.length < 2 || !ratings.data}
              onClick={() => ratings.data && setPicked((list) => byRating(list, ratings.data))}
            >
              <ListOrdered aria-hidden="true" className="size-4" />
              Ordenar pelo Griffy Rating
            </Button>
          ) : null}
        </div>
        <ErrorMessage error={ratings.error} />
        <ol className="flex flex-col divide-y divide-charcoal-800 rounded-lg border border-charcoal-800 text-sm">
          {picked.map((p, i) => (
            <li key={p.id} className="flex flex-wrap items-center gap-2 px-3 py-1.5">
              <span className="w-8 text-charcoal-400">{i + 1}º</span>
              <span className="flex-1">{p.name}</span>
              {mode === 'zigzag' && ratingOf(p.id) !== null ? (
                <span className="text-xs text-charcoal-400" title="Griffy Rating">
                  GR {ratingOf(p.id)}
                </span>
              ) : null}
              {p.platforms.length > 1 ? (
                <Select
                  aria-label={`Plataforma de ${p.name}`}
                  value={p.platformId ?? ''}
                  onChange={(e) =>
                    setPicked((list) =>
                      list.map((x) => (x.id === p.id ? { ...x, platformId: e.target.value || null } : x)),
                    )
                  }
                >
                  <option value="">Plataforma…</option>
                  {p.platforms.map((id) => (
                    <option key={id} value={id}>
                      {platformName(id)}
                    </option>
                  ))}
                </Select>
              ) : (
                <span className="text-xs text-charcoal-400">
                  {p.platformId ? platformName(p.platformId) : '—'}
                </span>
              )}
              <Button
                type="button"
                variant="ghost"
                aria-label={`Subir ${p.name}`}
                onClick={() => move(i, -1)}
              >
                <ArrowUp aria-hidden="true" className="size-4" />
              </Button>
              <Button
                type="button"
                variant="ghost"
                aria-label={`Descer ${p.name}`}
                onClick={() => move(i, 1)}
              >
                <ArrowDown aria-hidden="true" className="size-4" />
              </Button>
              <Button
                type="button"
                variant="ghost"
                aria-label={`Tirar ${p.name}`}
                onClick={() => setPicked((list) => list.filter((x) => x.id !== p.id))}
              >
                <Trash2 aria-hidden="true" className="size-4" />
              </Button>
            </li>
          ))}
        </ol>
        <ErrorMessage error={prepare.error} />
        <div className="flex justify-end">
          <Button type="submit" disabled={prepare.isPending || picked.length < 2}>
            {mode === 'random' ? 'Publicar compromisso' : 'Preparar distribuição'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}
