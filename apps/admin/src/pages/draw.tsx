import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Dices, FlaskConical, Play, RotateCcw, UserPlus, X } from 'lucide-react';
import { Badge, Button, Card, EmptyState, Field, PageHeader, Select, TextInput } from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage, Loading } from '../components';
import { DrawPresentation } from '../draw/DrawPresentation';
import type { AdminPage } from '../navigation';
import { useSeasons } from '../queries';
import {
  drawStatusAdminLabels,
  seasonStatusLabels,
  type DrawPresentation as Presentation,
  type DrawSummary,
  type Season,
} from '../types';

const drawsKey = (seasonId: string) => ['draws', seasonId] as const;
const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

/**
 * Verifiable draw (PROMPT 04). Official: only with frozen rules; preparing publishes the commitment; confirming
 * reveals the seed, publishes and applies the result. Test: same algorithm, never published nor applied.
 */
export function DrawPage({ page }: { page: AdminPage }) {
  const seasons = useSeasons();
  const [seasonId, setSeasonId] = useState('');
  const eligible = (seasons.data ?? []).filter((s) =>
    ['Registration', 'Draw', 'InProgress'].includes(s.status),
  );
  const selected = seasonId || eligible[0]?.id || '';

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      {seasons.isPending ? <Loading what="campeonatos" /> : null}
      <ErrorMessage error={seasons.error} />
      {seasons.data && eligible.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title="Nenhum campeonato pronto para sorteio"
          description="Abra as inscrições para testar o sorteio; feche e congele as regras para o sorteio oficial."
        />
      ) : null}
      {eligible.length > 0 ? (
        <>
          <Field label="Campeonato" htmlFor="draw-season" className="mb-6 max-w-md">
            <Select id="draw-season" value={selected} onChange={(e) => setSeasonId(e.target.value)}>
              {eligible.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name} · {s.edition} — {seasonStatusLabels[s.status]}
                </option>
              ))}
            </Select>
          </Field>
          {selected ? <SeasonDraws key={selected} seasonId={selected} /> : null}
        </>
      ) : null}
    </>
  );
}

function SeasonDraws({ seasonId }: { seasonId: string }) {
  const queryClient = useQueryClient();
  const season = useQuery({
    queryKey: ['season', seasonId],
    queryFn: () => apiFetch<Season>(`/api/seasons/${seasonId}`),
  });
  const draws = useQuery({
    queryKey: drawsKey(seasonId),
    queryFn: () => apiFetch<DrawSummary[]>(`/api/seasons/${seasonId}/draws`),
  });
  // DP-23: knockout without groups waiting for the draw of its next stage.
  const waiting = useQuery({
    queryKey: ['stages-waiting', seasonId],
    queryFn: () => apiFetch<string[]>(`/api/seasons/${seasonId}/draws/stages-waiting`),
  });
  const stageDraw = useMutation({
    meta: { success: 'drawPrepared' },
    mutationFn: (divisionId: string) =>
      apiFetch<DrawSummary>(`/api/seasons/${seasonId}/divisions/${divisionId}/stage-draw`, {
        method: 'POST',
      }),
    onSuccess: async (draw) => {
      await refresh();
      await queryClient.invalidateQueries({ queryKey: ['stages-waiting', seasonId] });
      setPresenting(draw.id);
    },
  });
  const [presenting, setPresenting] = useState<string | null>(null);
  const [cancelling, setCancelling] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [redrawing, setRedrawing] = useState<string | null>(null);
  const redraw = useMutation({
    meta: { success: 'drawRedone' },
    mutationFn: (divisionId: string) =>
      apiFetch<DrawSummary>(`/api/seasons/${seasonId}/divisions/${divisionId}/redraw`, {
        method: 'POST',
        json: { reason },
      }),
    onSuccess: async () => {
      setRedrawing(null);
      setReason('');
      await refresh();
      await queryClient.invalidateQueries({ queryKey: ['matches', seasonId] });
    },
  });

  const [reopening, setReopening] = useState(false);
  const [reopenReason, setReopenReason] = useState('');
  const reopen = useMutation({
    meta: { success: 'registrationReopened' },
    mutationFn: () =>
      apiFetch<{ seasonId: string; replacedDraws: number }>(`/api/seasons/${seasonId}/reopen-registration`, {
        method: 'POST',
        json: { reason: reopenReason },
      }),
    onSuccess: async () => {
      setReopening(false);
      setReopenReason('');
      await refresh();
      await queryClient.invalidateQueries({ queryKey: ['matches', seasonId] });
    },
  });

  const refresh = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: drawsKey(seasonId) }),
      queryClient.invalidateQueries({ queryKey: ['season', seasonId] }),
      queryClient.invalidateQueries({ queryKey: ['seasons'] }),
    ]);
  };

  const prepare = useMutation({
    meta: { success: 'drawPrepared' },
    mutationFn: (input: { divisionId: string; isTest: boolean }) =>
      apiFetch<DrawSummary>(`/api/seasons/${seasonId}/draws`, { method: 'POST', json: input }),
    onSuccess: async (draw) => {
      await refresh();
      setPresenting(draw.id);
    },
  });
  const cancel = useMutation({
    meta: { success: 'drawCancelled' },
    mutationFn: (id: string) =>
      apiFetch<DrawSummary>(`/api/draws/${id}/cancel`, { method: 'POST', json: { reason } }),
    onSuccess: async () => {
      setCancelling(null);
      setReason('');
      await refresh();
    },
  });

  if (season.isPending || draws.isPending) return <Loading what="sorteios" />;
  if (season.isError) return <ErrorMessage error={season.error} />;
  if (draws.isError) return <ErrorMessage error={draws.error} />;

  const s = season.data;
  return (
    <div className="flex flex-col gap-6">
      {s.status === 'Draw' || s.status === 'InProgress' ? (
        <Card className="flex flex-col gap-2" data-testid="late-entry">
          {reopening ? (
            <>
              <p className="text-sm text-charcoal-300">
                Para incluir ou tirar jogador antes do primeiro resultado (DP-28). Os sorteios atuais ficam
                públicos como "substituído" com o motivo e o calendário não jogado é desfeito. Depois ajuste
                os inscritos, feche as inscrições e faça o novo sorteio.
              </p>
              <Field
                label="Motivo público"
                htmlFor="reopen-reason"
                error={fieldError(reopen.error, 'reason')}
              >
                <TextInput
                  id="reopen-reason"
                  value={reopenReason}
                  placeholder="Ex.: inscrição tardia de um jogador antes da 1ª rodada"
                  onChange={(e) => setReopenReason(e.target.value)}
                />
              </Field>
              <ErrorMessage error={reopen.error} />
              <div className="flex gap-2">
                <Button variant="ghost" onClick={() => setReopening(false)}>
                  Voltar
                </Button>
                <Button variant="danger" onClick={() => reopen.mutate()} disabled={reopen.isPending}>
                  Reabrir inscrições
                </Button>
              </div>
            </>
          ) : (
            <Button
              variant="ghost"
              className="self-start"
              title="Incluir ou tirar jogador até o primeiro resultado do campeonato"
              onClick={() => setReopening(true)}
            >
              <UserPlus aria-hidden="true" className="size-4" /> Entrou ou saiu jogador?
            </Button>
          )}
        </Card>
      ) : null}
      {s.divisions.map((division) => {
        const pendingOfficial = draws.data.find(
          (d) => d.divisionId === division.id && !d.isTest && d.status === 'Committed',
        );
        const canOfficial =
          s.status === 'Draw' &&
          !pendingOfficial &&
          !draws.data.some((d) => d.divisionId === division.id && !d.isTest && d.status === 'Confirmed');
        return (
          <Card key={division.id} className="flex flex-col gap-3">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <h2 className="font-display text-lg font-semibold">{division.name}</h2>
              <div className="flex flex-wrap gap-2">
                <Button
                  variant="outline"
                  onClick={() => prepare.mutate({ divisionId: division.id, isTest: true })}
                  disabled={prepare.isPending}
                >
                  <FlaskConical aria-hidden="true" className="size-4" /> Sorteio de teste
                </Button>
                <Button
                  onClick={() => prepare.mutate({ divisionId: division.id, isTest: false })}
                  disabled={!canOfficial || prepare.isPending}
                >
                  <Dices aria-hidden="true" className="size-4" /> Preparar sorteio oficial
                </Button>
                {waiting.data?.includes(division.id) ? (
                  <Button onClick={() => stageDraw.mutate(division.id)} disabled={stageDraw.isPending}>
                    <Dices aria-hidden="true" className="size-4" /> Sortear próxima fase
                  </Button>
                ) : null}
              </div>
            </div>
            {draws.data.some((d) => d.divisionId === division.id && !d.isTest && d.status === 'Confirmed') &&
            s.status === 'InProgress' ? (
              <div className="flex flex-col gap-2">
                {redrawing === division.id ? (
                  <div className="flex flex-col gap-2 rounded-lg border border-warning/50 p-3">
                    <p className="text-sm text-charcoal-300">
                      Só é possível antes de qualquer resultado. O sorteio atual fica público como
                      "substituído" com o motivo, o calendário não jogado é desfeito e um novo sorteio
                      verificável precisa ser preparado.
                    </p>
                    <Field
                      label="Motivo público"
                      htmlFor={`redraw-${division.id}`}
                      error={fieldError(redraw.error, 'reason')}
                    >
                      <TextInput
                        id={`redraw-${division.id}`}
                        value={reason}
                        onChange={(e) => setReason(e.target.value)}
                      />
                    </Field>
                    <ErrorMessage error={redraw.error} />
                    <div className="flex gap-2">
                      <Button variant="ghost" onClick={() => setRedrawing(null)}>
                        Voltar
                      </Button>
                      <Button
                        variant="danger"
                        onClick={() => redraw.mutate(division.id)}
                        disabled={redraw.isPending}
                      >
                        Confirmar novo sorteio
                      </Button>
                    </div>
                  </div>
                ) : (
                  <Button variant="ghost" className="self-start" onClick={() => setRedrawing(division.id)}>
                    <RotateCcw aria-hidden="true" className="size-4" /> Refazer sorteio (admin)
                  </Button>
                )}
              </div>
            ) : null}
            {s.status === 'Registration' ? (
              <p className="text-xs text-charcoal-400">
                O sorteio oficial só fica disponível depois de fechar as inscrições e congelar as regras (aba
                Validação em Campeonatos). O teste usa as inscrições atuais e nunca é publicado.
              </p>
            ) : null}
          </Card>
        );
      })}
      <ErrorMessage error={prepare.error ?? stageDraw.error} />

      <Card className="overflow-x-auto p-0">
        <table className="w-full text-left text-sm">
          <thead className="text-xs uppercase tracking-wider text-charcoal-400">
            <tr>
              <th className="px-4 py-2">Divisão</th>
              <th className="px-4 py-2">Tipo</th>
              <th className="px-4 py-2">Status</th>
              <th className="px-4 py-2">Preparado em</th>
              <th className="px-4 py-2" />
            </tr>
          </thead>
          <tbody>
            {draws.data.length === 0 ? (
              <tr>
                <td colSpan={5} className="px-4 py-6 text-center text-charcoal-400">
                  Nenhum sorteio ainda.
                </td>
              </tr>
            ) : null}
            {draws.data.map((d) => (
              <tr key={d.id} className="border-t border-charcoal-800 align-top">
                <td className="px-4 py-2">{d.divisionName}</td>
                <td className="px-4 py-2">
                  {d.isTest ? (
                    <Badge className="border-warning text-warning">Teste</Badge>
                  ) : (
                    <Badge>Oficial</Badge>
                  )}
                </td>
                <td className="px-4 py-2 text-charcoal-300">
                  {drawStatusAdminLabels[d.status]}
                  {d.cancelReason ? <span className="block text-xs">Motivo: {d.cancelReason}</span> : null}
                </td>
                <td className="px-4 py-2 text-charcoal-300">{dateTime.format(new Date(d.createdAt))}</td>
                <td className="px-4 py-2 text-right">
                  <div className="flex justify-end gap-1">
                    {d.status !== 'Cancelled' ? (
                      <Button variant="ghost" onClick={() => setPresenting(d.id)}>
                        <Play aria-hidden="true" className="size-4" /> Apresentar
                      </Button>
                    ) : null}
                    {d.status === 'Committed' ? (
                      <Button variant="ghost" onClick={() => setCancelling(d.id)}>
                        <X aria-hidden="true" className="size-4" /> Cancelar
                      </Button>
                    ) : null}
                  </div>
                  {cancelling === d.id ? (
                    <div className="mt-2 flex flex-col items-end gap-2 text-left">
                      <Field
                        label={d.isTest ? 'Motivo (opcional)' : 'Motivo público (aparece na Transparência)'}
                        htmlFor={`cancel-${d.id}`}
                        error={fieldError(cancel.error, 'reason')}
                        className="w-full min-w-64"
                      >
                        <TextInput
                          id={`cancel-${d.id}`}
                          value={reason}
                          onChange={(e) => setReason(e.target.value)}
                        />
                      </Field>
                      <div className="flex gap-2">
                        <Button variant="ghost" onClick={() => setCancelling(null)}>
                          Voltar
                        </Button>
                        <Button
                          variant="danger"
                          onClick={() => cancel.mutate(d.id)}
                          disabled={cancel.isPending}
                        >
                          Confirmar cancelamento
                        </Button>
                      </div>
                    </div>
                  ) : null}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Card>

      {presenting ? (
        <PresentationLoader id={presenting} onClose={() => setPresenting(null)} onChanged={refresh} />
      ) : null}
    </div>
  );
}

function PresentationLoader({
  id,
  onClose,
  onChanged,
}: {
  id: string;
  onClose: () => void;
  onChanged: () => Promise<void>;
}) {
  const queryClient = useQueryClient();
  const presentation = useQuery({
    queryKey: ['draw-presentation', id],
    queryFn: () => apiFetch<Presentation>(`/api/draws/${id}/presentation`),
  });
  const confirm = useMutation({
    meta: { success: 'drawConfirmed' },
    mutationFn: () => apiFetch<DrawSummary>(`/api/draws/${id}/confirm`, { method: 'POST' }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: ['draw-presentation', id] });
      await onChanged();
    },
  });

  if (presentation.isPending) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-charcoal-950/90">
        <Loading what="apresentação" />
      </div>
    );
  }

  if (presentation.isError) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-charcoal-950/90 p-6">
        <Card className="max-w-md">
          <ErrorMessage error={presentation.error} />
          <Button className="mt-4" onClick={onClose}>
            Fechar
          </Button>
        </Card>
      </div>
    );
  }

  return (
    <DrawPresentation
      data={presentation.data}
      onClose={onClose}
      onConfirm={presentation.data.draw.status === 'Committed' ? () => confirm.mutate() : undefined}
      confirming={confirm.isPending}
    />
  );
}
