import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, Check, RefreshCw, Shuffle, Trophy, Undo2, UserX, X } from 'lucide-react';
import { Badge, Button, Field, Select, TextInput } from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage } from '../components';
import { useParticipants, useTeams } from '../queries';
import {
  clubConflictLabels,
  criterionLabels,
  type ClubConflictRule,
  type EventFinal,
  type FinalSlot,
  type LeagueEvent,
  type NormalizedCriterion,
  type QualificationRules,
} from '../types';

const allCriteria: NormalizedCriterion[] = [
  'PointsRate',
  'GoalDifferencePerMatch',
  'GoalsForPerMatch',
  'GriffyRating',
];

function slotLabel(slot: FinalSlot) {
  if (slot.kind === 'Invite') return `Convite ${slot.number}`;
  if (slot.kind === 'Best') return `Melhor campanha ${slot.number}`;
  return `${slot.number}º · ${slot.source ?? '—'}`;
}

/**
 * MVP 3 E4: the final of an event. Slots fill themselves when the competitions close; the organizer only records
 * declines, qualifier-match winners and the club draw of finalists in conflict. Everything is public.
 */
export function FinalSection({ event }: { event: LeagueEvent }) {
  const queryClient = useQueryClient();
  const key = ['event-final', event.id];
  const final = useQuery({
    queryKey: key,
    queryFn: () => apiFetch<EventFinal>(`/api/events/${event.id}/final`),
  });
  const competition = event.competitions.find((c) => c.role === 'Final' && !c.isArchived);
  const realClubs = competition?.modality === 'RealClubs';
  const refresh = async (data: EventFinal) => {
    queryClient.setQueryData(key, data);
    await queryClient.invalidateQueries({ queryKey: ['events'] });
    await queryClient.invalidateQueries({ queryKey: ['seasons'] });
  };
  const post = (path: string, json?: unknown) =>
    apiFetch<EventFinal>(`/api/events/${event.id}/final${path}`, { method: 'POST', json });
  const sync = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => post('/sync'),
    onSuccess: refresh,
  });
  const revoke = useMutation({
    meta: { success: 'saved' },
    mutationFn: (id: string) => post(`/decisions/${id}/revoke`),
    onSuccess: refresh,
  });
  const prepareClubs = useMutation({
    meta: { success: 'saved' },
    mutationFn: () => post('/club-draw'),
    onSuccess: refresh,
  });
  const confirmClubs = useMutation({
    meta: { success: 'saved' },
    mutationFn: (id: string) => post(`/club-draw/${id}/confirm`),
    onSuccess: refresh,
  });
  const [cancelReason, setCancelReason] = useState('');
  const cancelClubs = useMutation({
    meta: { success: 'saved' },
    mutationFn: (id: string) => post(`/club-draw/${id}/cancel`, { reason: cancelReason }),
    onSuccess: refresh,
  });

  if (!final.data) return <ErrorMessage error={final.error} />;
  const f = final.data;
  const open = f.status === 'Draft' || f.status === 'Registration';

  return (
    <section
      className="flex flex-col gap-3 rounded-lg border border-charcoal-800 p-3"
      data-testid="final-section"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="flex items-center gap-2 font-display font-semibold">
          <Trophy aria-hidden="true" className="size-4 text-gold-300" /> Final: {f.name}
        </p>
        <div className="flex flex-wrap items-center gap-2">
          <Badge>{f.complete ? 'Vagas definidas' : 'Vagas em aberto'}</Badge>
          {open ? (
            <Button variant="ghost" onClick={() => sync.mutate()} disabled={sync.isPending}>
              <RefreshCw aria-hidden="true" className="size-4" /> Atualizar vagas
            </Button>
          ) : null}
        </div>
      </div>

      {open ? <RulesForm event={event} rules={f.rules} realClubs={realClubs} onSaved={refresh} /> : null}

      <ul className="flex flex-col divide-y divide-charcoal-800 rounded-lg border border-charcoal-800">
        {f.slots.map((slot) => (
          <SlotRow
            key={`${slot.kind}-${slot.sourceSeasonId ?? ''}-${slot.number}`}
            slot={slot}
            open={open}
            event={event}
            onSaved={refresh}
          />
        ))}
      </ul>

      {realClubs && open && (f.needClub.length > 0 || f.pendingClubDrawId) ? (
        <div className="flex flex-col gap-2 rounded-lg bg-charcoal-900 p-3 text-sm">
          <p>
            Precisam de clube novo (mesmas estrelas):{' '}
            {f.needClub.map((c) => c.name).join(', ') || 'sorteio preparado'}
          </p>
          {f.pendingClubDrawId ? (
            <div className="flex flex-wrap items-end gap-2">
              <Button
                onClick={() => confirmClubs.mutate(f.pendingClubDrawId as string)}
                disabled={confirmClubs.isPending}
              >
                <Check aria-hidden="true" className="size-4" /> Confirmar sorteio de clubes
              </Button>
              <Field label="Motivo público para cancelar" htmlFor="final-cancel-clubs">
                <TextInput
                  id="final-cancel-clubs"
                  value={cancelReason}
                  onChange={(e) => setCancelReason(e.target.value)}
                />
              </Field>
              <Button
                variant="ghost"
                onClick={() => cancelClubs.mutate(f.pendingClubDrawId as string)}
                disabled={cancelClubs.isPending}
              >
                <X aria-hidden="true" className="size-4" /> Cancelar
              </Button>
            </div>
          ) : (
            <Button variant="outline" onClick={() => prepareClubs.mutate()} disabled={prepareClubs.isPending}>
              <Shuffle aria-hidden="true" className="size-4" /> Preparar sorteio de clubes
            </Button>
          )}
        </div>
      ) : null}

      {f.decisions.length > 0 ? (
        <div className="text-sm">
          <p className="text-xs uppercase tracking-wider text-charcoal-400">Decisões públicas</p>
          <ul className="mt-1 flex flex-col gap-1">
            {f.decisions.map((d) => (
              <li key={d.id} className="flex flex-wrap items-center justify-between gap-2">
                <span className={d.isActive ? '' : 'text-charcoal-500 line-through'}>
                  {d.kind === 'Decline'
                    ? `${d.name} abriu mão da vaga`
                    : `${d.name} venceu o jogo classificatório`}
                  {' — '}
                  {d.publicNote}
                </span>
                {d.isActive && open ? (
                  <Button variant="ghost" onClick={() => revoke.mutate(d.id)} disabled={revoke.isPending}>
                    <Undo2 aria-hidden="true" className="size-4" /> Desfazer
                  </Button>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      <ErrorMessage
        error={sync.error ?? revoke.error ?? prepareClubs.error ?? confirmClubs.error ?? cancelClubs.error}
      />
    </section>
  );
}

function SlotRow({
  slot,
  open,
  event,
  onSaved,
}: {
  slot: FinalSlot;
  open: boolean;
  event: LeagueEvent;
  onSaved: (f: EventFinal) => Promise<void>;
}) {
  const [mode, setMode] = useState<'decline' | 'playoff' | null>(null);
  const [note, setNote] = useState('');
  const [winner, setWinner] = useState(slot.tied[0]?.id ?? '');
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      mode === 'decline'
        ? apiFetch<EventFinal>(`/api/events/${event.id}/final/decline`, {
            method: 'POST',
            json: { participantId: slot.participantId, publicNote: note },
          })
        : apiFetch<EventFinal>(`/api/events/${event.id}/final/playoff`, {
            method: 'POST',
            json: { tied: slot.tied.map((t) => t.id), winnerId: winner, publicNote: note },
          }),
    onSuccess: async (data) => {
      setMode(null);
      setNote('');
      await onSaved(data);
    },
  });

  return (
    <li className="flex flex-col gap-2 px-3 py-2 text-sm" data-testid="final-slot">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <p className="text-xs text-charcoal-400">{slotLabel(slot)}</p>
          <p className="font-medium">
            {slot.name ?? <span className="text-charcoal-400">{slot.pending}</span>}
            {slot.substitute ? <Badge className="ml-2">Substituto</Badge> : null}
          </p>
        </div>
        {open && slot.participantId && slot.kind !== 'Invite' ? (
          <Button variant="ghost" onClick={() => setMode(mode === 'decline' ? null : 'decline')}>
            <UserX aria-hidden="true" className="size-4" /> Desistiu
          </Button>
        ) : null}
        {open && slot.tied.length > 1 ? (
          <Button variant="outline" onClick={() => setMode(mode === 'playoff' ? null : 'playoff')}>
            Jogo classificatório
          </Button>
        ) : null}
      </div>
      {mode ? (
        <form
          className="flex flex-wrap items-end gap-2"
          onSubmit={(e) => {
            e.preventDefault();
            save.mutate();
          }}
          noValidate
        >
          {mode === 'playoff' ? (
            <Field label="Vencedor" htmlFor={`final-winner-${slot.number}`}>
              <Select
                id={`final-winner-${slot.number}`}
                value={winner}
                onChange={(e) => setWinner(e.target.value)}
              >
                {slot.tied.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name}
                  </option>
                ))}
              </Select>
            </Field>
          ) : null}
          <Field
            label={mode === 'decline' ? 'Nota pública (motivo)' : 'Nota pública (placar)'}
            htmlFor={`final-note-${slot.kind}-${slot.number}`}
            error={fieldError(save.error, 'publicNote')}
          >
            <TextInput
              id={`final-note-${slot.kind}-${slot.number}`}
              value={note}
              onChange={(e) => setNote(e.target.value)}
            />
          </Field>
          <Button type="submit" disabled={save.isPending}>
            Registrar
          </Button>
          <ErrorMessage error={save.error} />
        </form>
      ) : null}
    </li>
  );
}

function RulesForm({
  event,
  rules,
  realClubs,
  onSaved,
}: {
  event: LeagueEvent;
  rules: QualificationRules;
  realClubs: boolean;
  onSaved: (f: EventFinal) => Promise<void>;
}) {
  const [perCompetition, setPer] = useState(String(rules.perCompetition));
  const [bestOf, setBest] = useState(String(rules.bestOf));
  const [criteria, setCriteria] = useState<NormalizedCriterion[]>(rules.criteria);
  const [clubConflict, setConflict] = useState<ClubConflictRule>(rules.clubConflict);
  const [invites, setInvites] = useState<string[]>(rules.invites);
  const [pick, setPick] = useState('');
  const clubsModality = event.competitions.some((c) => c.role === 'Final' && c.modality === 'Clubs');
  const participants = useParticipants();
  const teams = useTeams();
  const options = clubsModality
    ? (teams.data ?? []).map((t) => ({ id: t.id, name: t.name }))
    : (participants.data ?? [])
        .filter((p) => p.status === 'Active')
        .map((p) => ({ id: p.id, name: p.displayName }));
  const nameOf = (id: string) => options.find((o) => o.id === id)?.name ?? id;
  const missing = allCriteria.filter((c) => !criteria.includes(c));
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<EventFinal>(`/api/events/${event.id}/final/rules`, {
        method: 'PUT',
        json: {
          perCompetition: Number(perCompetition),
          bestOf: Number(bestOf),
          criteria,
          clubConflict,
          invites,
        },
      }),
    onSuccess: onSaved,
  });
  const move = (i: number, d: number) => {
    const next = [...criteria];
    const [item] = next.splice(i, 1);
    if (item) next.splice(i + d, 0, item);
    setCriteria(next);
  };

  return (
    <details className="rounded-lg bg-charcoal-900 p-3 text-sm">
      <summary className="cursor-pointer font-medium">Regras de classificação</summary>
      <form
        className="mt-3 flex flex-col gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
        noValidate
      >
        <div className="grid gap-3 md:grid-cols-2">
          <Field
            label="Vagas por chave (1 = campeão)"
            htmlFor="final-per"
            error={fieldError(save.error, 'perCompetition')}
          >
            <TextInput
              id="final-per"
              type="number"
              min={0}
              max={16}
              value={perCompetition}
              onChange={(e) => setPer(e.target.value)}
            />
          </Field>
          <Field
            label="Melhores entre as chaves"
            htmlFor="final-best"
            error={fieldError(save.error, 'bestOf')}
          >
            <TextInput
              id="final-best"
              type="number"
              min={0}
              max={32}
              value={bestOf}
              onChange={(e) => setBest(e.target.value)}
            />
          </Field>
        </div>
        <div>
          <p className="text-xs uppercase tracking-wider text-charcoal-400">
            Critérios entre chaves (empate em tudo: jogo classificatório)
          </p>
          <ol className="mt-1 flex flex-col gap-1">
            {criteria.map((c, i) => (
              <li key={c} className="flex items-center gap-2">
                <span className="flex-1">
                  {i + 1}. {criterionLabels[c]}
                </span>
                <Button
                  variant="ghost"
                  aria-label={`Subir ${criterionLabels[c]}`}
                  disabled={i === 0}
                  onClick={() => move(i, -1)}
                >
                  <ArrowUp aria-hidden="true" className="size-4" />
                </Button>
                <Button
                  variant="ghost"
                  aria-label={`Descer ${criterionLabels[c]}`}
                  disabled={i === criteria.length - 1}
                  onClick={() => move(i, 1)}
                >
                  <ArrowDown aria-hidden="true" className="size-4" />
                </Button>
                <Button
                  variant="ghost"
                  aria-label={`Remover ${criterionLabels[c]}`}
                  disabled={criteria.length === 1}
                  onClick={() => setCriteria(criteria.filter((x) => x !== c))}
                >
                  <X aria-hidden="true" className="size-4" />
                </Button>
              </li>
            ))}
          </ol>
          {missing.length > 0 ? (
            <div className="mt-1 flex flex-wrap gap-1">
              {missing.map((c) => (
                <Button key={c} variant="outline" onClick={() => setCriteria([...criteria, c])}>
                  + {criterionLabels[c]}
                </Button>
              ))}
            </div>
          ) : null}
        </div>
        {realClubs ? (
          <Field label="Clube repetido entre finalistas" htmlFor="final-conflict">
            <Select
              id="final-conflict"
              value={clubConflict}
              onChange={(e) => setConflict(e.target.value as ClubConflictRule)}
            >
              {(Object.keys(clubConflictLabels) as ClubConflictRule[]).map((r) => (
                <option key={r} value={r}>
                  {clubConflictLabels[r]}
                </option>
              ))}
            </Select>
          </Field>
        ) : null}
        <div className="flex flex-col gap-1">
          <Field
            label="Convidados (aparecem como convite)"
            htmlFor="final-invite"
            error={fieldError(save.error, 'invites')}
          >
            <div className="flex gap-2">
              <Select id="final-invite" value={pick} onChange={(e) => setPick(e.target.value)}>
                <option value="">Escolha…</option>
                {options
                  .filter((o) => !invites.includes(o.id))
                  .map((o) => (
                    <option key={o.id} value={o.id}>
                      {o.name}
                    </option>
                  ))}
              </Select>
              <Button
                variant="outline"
                disabled={!pick}
                onClick={() => {
                  setInvites([...invites, pick]);
                  setPick('');
                }}
              >
                Convidar
              </Button>
            </div>
          </Field>
          {invites.length > 0 ? (
            <div className="flex flex-wrap gap-1">
              {invites.map((id) => (
                <Button key={id} variant="ghost" onClick={() => setInvites(invites.filter((x) => x !== id))}>
                  {nameOf(id)} <X aria-hidden="true" className="size-3" />
                </Button>
              ))}
            </div>
          ) : null}
        </div>
        <ErrorMessage error={save.error} />
        <div className="flex justify-end">
          <Button type="submit" disabled={save.isPending}>
            Salvar regras
          </Button>
        </div>
      </form>
    </details>
  );
}
