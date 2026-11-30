import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Badge, Button, Field, Select, TextInput } from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { ClosingProposal, DivisionClosing } from '../types';

const stars = (n: number) => '★'.repeat(n);

/**
 * Season closing: the system proposes the podium (table or bracket), the organizer confirms in one step and the
 * modal closes. A different podium (or a format without a decider) asks for a public reason.
 */
export function ClosingForm({ seasonId, onClose }: { seasonId: string; onClose: () => void }) {
  const queryClient = useQueryClient();
  const proposal = useQuery({
    queryKey: ['closing', seasonId],
    queryFn: () => apiFetch<ClosingProposal>(`/api/seasons/${seasonId}/closing`),
  });

  if (proposal.isPending) {
    return (
      <Panel title="Encerrar campeonato" onClose={onClose}>
        <Loading what="proposta de pódio" />
      </Panel>
    );
  }

  if (proposal.isError) {
    return (
      <Panel title="Encerrar campeonato" onClose={onClose}>
        <ErrorMessage error={proposal.error} />
      </Panel>
    );
  }

  return (
    <ClosingEditor
      proposal={proposal.data}
      onClose={onClose}
      onDone={async () => {
        await Promise.all(
          [
            ['seasons'],
            ['season', seasonId],
            ['matches', seasonId],
            ['stats'],
            ['dashboard'],
            ['hall-of-fame'],
          ].map((queryKey) => queryClient.invalidateQueries({ queryKey })),
        );
        onClose();
      }}
    />
  );
}

type Podium = { championId: string; runnerUpId: string; thirdId: string; publicReason: string };

function ClosingEditor({
  proposal,
  onClose,
  onDone,
}: {
  proposal: ClosingProposal;
  onClose: () => void;
  onDone: () => Promise<void>;
}) {
  const [podiums, setPodiums] = useState<Record<string, Podium>>(() =>
    Object.fromEntries(
      proposal.divisions.map((d) => [
        d.divisionId,
        {
          championId: d.championId ?? '',
          runnerUpId: d.runnerUpId ?? '',
          thirdId: d.thirdId ?? '',
          publicReason: '',
        },
      ]),
    ),
  );
  const close = useMutation({
    meta: { success: 'seasonClosed' },
    mutationFn: () =>
      apiFetch(`/api/seasons/${proposal.seasonId}/close`, {
        method: 'POST',
        json: {
          divisions: proposal.divisions.map((d) => {
            const p = podiums[d.divisionId];
            return {
              divisionId: d.divisionId,
              championId: p?.championId ?? '',
              runnerUpId: p?.runnerUpId || null,
              thirdId: p?.thirdId || null,
              publicReason: p?.publicReason.trim() || null,
            };
          }),
        },
      }),
    onSuccess: onDone,
  });

  const changed = (d: DivisionClosing) => {
    const p = podiums[d.divisionId];
    return (
      !d.computed ||
      p?.championId !== (d.championId ?? '') ||
      p.runnerUpId !== (d.runnerUpId ?? '') ||
      p.thirdId !== (d.thirdId ?? '')
    );
  };
  const set = (divisionId: string, change: Partial<Podium>) =>
    setPodiums((all) => ({ ...all, [divisionId]: { ...(all[divisionId] as Podium), ...change } }));
  const pending = proposal.divisions.reduce((sum, d) => sum + d.pendingMatches, 0);

  return (
    <Panel title="Encerrar campeonato" onClose={onClose} size="lg">
      <form
        className="flex flex-col gap-5"
        onSubmit={(e) => {
          e.preventDefault();
          close.mutate();
        }}
      >
        <p className="text-sm text-charcoal-300">
          Depois de encerrado, o campeonato fica somente leitura e os títulos vão para o Hall da Fama. Só é
          possível mudar depois reabrindo com motivo público.
          {proposal.category === 'Friendly' ? ' Amistoso: encerra sem gerar títulos.' : ''}
        </p>
        {pending > 0 ? (
          <p className="rounded-lg border border-warning/50 bg-warning/10 px-3 py-2 text-sm text-warning">
            Ainda há {pending} partida(s) sem resultado. Lance, aplique WO ou anule antes de encerrar.
          </p>
        ) : null}
        {proposal.divisions.map((d) => {
          const p = podiums[d.divisionId] as Podium;
          const option = (
            value: string,
            onChange: (v: string) => void,
            id: string,
            label: string,
            required: boolean,
          ) => (
            <Field label={label} htmlFor={id}>
              <Select id={id} value={value} required={required} onChange={(e) => onChange(e.target.value)}>
                <option value="">{required ? 'Escolha' : 'Nenhum'}</option>
                {d.candidates.map((c) => (
                  <option key={c.participantId} value={c.participantId}>
                    {c.name}
                  </option>
                ))}
              </Select>
            </Field>
          );
          return (
            <fieldset
              key={d.divisionId}
              className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3"
            >
              <legend className="flex items-center gap-2 px-1 font-display font-semibold">
                {d.division} <Badge title="Peso do título">{stars(d.titleWeight)}</Badge>
              </legend>
              {d.computed ? (
                <p className="text-xs text-success">
                  Proposta do sistema (tabela ou chaveamento). Confira e confirme.
                </p>
              ) : (
                <p className="text-xs text-warning">{d.issue}</p>
              )}
              <div className="grid gap-3 sm:grid-cols-3">
                {option(
                  p.championId,
                  (v) => set(d.divisionId, { championId: v }),
                  `c-${d.divisionId}`,
                  'Campeão',
                  true,
                )}
                {option(
                  p.runnerUpId,
                  (v) => set(d.divisionId, { runnerUpId: v }),
                  `v-${d.divisionId}`,
                  'Vice',
                  false,
                )}
                {option(
                  p.thirdId,
                  (v) => set(d.divisionId, { thirdId: v }),
                  `t-${d.divisionId}`,
                  '3º lugar',
                  false,
                )}
              </div>
              {changed(d) ? (
                <Field
                  label="Motivo público (aparece no Hall da Fama)"
                  htmlFor={`r-${d.divisionId}`}
                  error={fieldError(close.error, `divisions.${d.divisionId}`)}
                >
                  <TextInput
                    id={`r-${d.divisionId}`}
                    required
                    minLength={5}
                    maxLength={500}
                    value={p.publicReason}
                    onChange={(e) => set(d.divisionId, { publicReason: e.target.value })}
                  />
                </Field>
              ) : null}
            </fieldset>
          );
        })}
        <ErrorMessage error={close.error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            Cancelar
          </Button>
          <Button type="submit" disabled={close.isPending || !proposal.canClose}>
            {close.isPending ? 'Encerrando…' : 'Confirmar e encerrar'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}

/** Audited reopening: titles are revoked with the public reason (kept in the Hall of Fame history). */
export function ReopenForm({ seasonId, onClose }: { seasonId: string; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [reason, setReason] = useState('');
  const reopen = useMutation({
    meta: { success: 'seasonReopened' },
    mutationFn: () =>
      apiFetch(`/api/seasons/${seasonId}/reopen`, { method: 'POST', json: { publicReason: reason } }),
    onSuccess: async () => {
      await Promise.all(
        [['seasons'], ['season', seasonId], ['hall-of-fame']].map((queryKey) =>
          queryClient.invalidateQueries({ queryKey }),
        ),
      );
      onClose();
    },
  });
  return (
    <Panel title="Reabrir campeonato" onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          reopen.mutate();
        }}
      >
        <p className="text-sm text-charcoal-300">
          Os títulos deste campeonato são revogados (continuam visíveis no histórico com o motivo) e os
          resultados voltam a poder ser corrigidos.
        </p>
        <Field
          label="Motivo público"
          htmlFor="reopen-reason"
          error={fieldError(reopen.error, 'publicReason')}
        >
          <TextInput
            id="reopen-reason"
            required
            minLength={5}
            maxLength={500}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
          />
        </Field>
        <ErrorMessage error={reopen.error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            Cancelar
          </Button>
          <Button type="submit" variant="danger" disabled={reopen.isPending}>
            Reabrir
          </Button>
        </div>
      </form>
    </Panel>
  );
}

/** Exclusion (repeat offence or withdrawal): every remaining match of the player becomes a walkover (DP-07). */
export function ExcludeForm({
  seasonId,
  players,
  onClose,
}: {
  seasonId: string;
  players: { id: string; name: string }[];
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const [participantId, setParticipantId] = useState('');
  const [reason, setReason] = useState('');
  const exclude = useMutation({
    meta: { success: 'participantExcluded' },
    mutationFn: () =>
      apiFetch(`/api/seasons/${seasonId}/exclude`, {
        method: 'POST',
        json: { participantId, publicReason: reason },
      }),
    onSuccess: async () => {
      await Promise.all(
        [['matches', seasonId], ['standings', seasonId], ['stats'], ['dashboard']].map((queryKey) =>
          queryClient.invalidateQueries({ queryKey }),
        ),
      );
      onClose();
    },
  });
  return (
    <Panel title="Excluir jogador do campeonato" onClose={onClose}>
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          exclude.mutate();
        }}
      >
        <p className="text-sm text-charcoal-300">
          Para reincidência em resultado combinado ou desistência. Todos os jogos que ainda faltam viram WO
          para os adversários, com o motivo público. Resultados já jogados continuam valendo.
        </p>
        <Field label="Jogador" htmlFor="ex-player" error={fieldError(exclude.error, 'participantId')}>
          <Select
            id="ex-player"
            required
            value={participantId}
            onChange={(e) => setParticipantId(e.target.value)}
          >
            <option value="">Escolha</option>
            {players.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Motivo público" htmlFor="ex-reason" error={fieldError(exclude.error, 'publicReason')}>
          <TextInput
            id="ex-reason"
            required
            minLength={5}
            maxLength={480}
            value={reason}
            onChange={(e) => setReason(e.target.value)}
          />
        </Field>
        <ErrorMessage error={exclude.error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            Cancelar
          </Button>
          <Button type="submit" variant="danger" disabled={exclude.isPending}>
            Excluir
          </Button>
        </div>
      </form>
    </Panel>
  );
}
