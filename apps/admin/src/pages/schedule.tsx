import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { AlarmClock, CalendarClock, LayoutGrid, MessageCircle } from 'lucide-react';
import { Badge, Button, Card, Field, Hint, TextInput } from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage } from '../components';
import type { GridPlan, Match, Season } from '../types';
import { formatKickOff, hourOnly, toLocalInput, whatsAppLink } from '../time';

const matchesKey = (seasonId: string) => ['matches', seasonId] as const;

/** D16: kick-off time, pending walkover (one-click confirmation) and WhatsApp message of one match. */
export function MatchSchedule({
  season,
  match,
  editable,
}: {
  season: Season;
  match: Match;
  editable: boolean;
}) {
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const [value, setValue] = useState(toLocalInput(match.scheduledAt));
  const refresh = () => queryClient.invalidateQueries({ queryKey: matchesKey(season.id) });
  const schedule = useMutation({
    meta: { success: 'saved' },
    mutationFn: (localTime: string | null) =>
      apiFetch<Match>(`/api/matches/${match.id}/schedule`, {
        method: 'PUT',
        json: { localTime: localTime ? `${localTime}:00` : null },
      }),
    onSuccess: async () => {
      setOpen(false);
      await refresh();
    },
  });
  const confirm = useMutation({
    meta: { success: 'walkoverApplied' },
    mutationFn: (winnerId: string) =>
      apiFetch<Match>(`/api/matches/${match.id}/pending-walkover`, { method: 'POST', json: { winnerId } }),
    onSuccess: async () => {
      await refresh();
      await queryClient.invalidateQueries({ queryKey: ['standings', season.id] });
    },
  });
  const scheduled = match.state === 'Scheduled';
  const checkedIn = match.checkedIn ?? [];
  const present = [match.home, match.away].filter((side) => checkedIn.includes(side.participantId));
  const suggested = present.length === 1 ? present[0] : undefined;

  return (
    <div className="flex flex-col gap-2 text-xs" data-testid="match-schedule">
      <div className="flex flex-wrap items-center gap-2">
        {match.scheduledAt ? (
          <span className="flex items-center gap-1 text-charcoal-300">
            <CalendarClock aria-hidden="true" className="size-3.5" /> {formatKickOff(match.scheduledAt)}
          </span>
        ) : null}
        {match.walkoverPending ? (
          <Badge className="border-warning text-warning" data-testid="walkover-pending">
            <AlarmClock aria-hidden="true" className="size-3" /> WO pendente
          </Badge>
        ) : null}
        {checkedIn.length > 0
          ? [match.home, match.away]
              .filter((side) => checkedIn.includes(side.participantId))
              .map((side) => (
                <Badge
                  key={side.participantId}
                  className="border-success text-success"
                  data-testid="checked-in"
                >
                  Check-in: {side.name}
                </Badge>
              ))
          : null}
        {editable && scheduled ? (
          <Button variant="ghost" className="px-2 py-1 text-xs" onClick={() => setOpen((o) => !o)}>
            {match.scheduledAt ? 'Mudar horário' : 'Marcar horário'}
          </Button>
        ) : null}
        {scheduled ? (
          <a
            href={whatsAppLink(season, match)}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex items-center gap-1 rounded-lg px-2 py-1 text-charcoal-300 hover:text-gold-300"
            title="Abre o WhatsApp com a mensagem pronta"
          >
            <MessageCircle aria-hidden="true" className="size-3.5" /> WhatsApp
          </a>
        ) : null}
      </div>
      {open ? (
        <form
          className="flex flex-wrap items-end gap-2"
          noValidate
          onSubmit={(e) => {
            e.preventDefault();
            schedule.mutate(value || null);
          }}
        >
          <Field
            label={
              <Hint label="Horário (Brasília)">Horário de São Paulo. Vazio tira o horário marcado.</Hint>
            }
            htmlFor={`kick-${match.id}`}
            error={fieldError(schedule.error, 'status')}
          >
            <TextInput
              id={`kick-${match.id}`}
              type="datetime-local"
              value={value}
              onChange={(e) => setValue(e.target.value)}
            />
          </Field>
          <Button type="submit" disabled={schedule.isPending}>
            Salvar horário
          </Button>
        </form>
      ) : null}
      {editable && match.walkoverPending ? (
        <div className="flex flex-wrap items-center gap-2 rounded-lg border border-warning/40 bg-warning/10 p-2">
          <span>
            Quem compareceu?
            {suggested ? (
              <span data-testid="walkover-suggestion"> Sugestão: {suggested.name} fez check-in.</span>
            ) : null}
          </span>
          {[match.home, match.away].map((side) => (
            <Button
              key={side.participantId}
              variant={suggested?.participantId === side.participantId ? 'primary' : 'outline'}
              className="px-2 py-1 text-xs"
              disabled={confirm.isPending}
              onClick={() => confirm.mutate(side.participantId)}
            >
              WO para {side.name}
            </Button>
          ))}
        </div>
      ) : null}
      <ErrorMessage error={schedule.error ?? confirm.error} />
    </div>
  );
}

/** D16 short tournament: places every match without result in time slots and shows if the event fits. */
export function ShortTournamentGrid({ season }: { season: Season }) {
  const queryClient = useQueryClient();
  const [start, setStart] = useState('');
  const [interval, setInterval] = useState(String(season.schedule.maxIntervalMinutes));
  const [simultaneous, setSimultaneous] = useState('2');
  const [periodEnd, setPeriodEnd] = useState('');
  const run = useMutation({
    meta: { success: 'saved' },
    mutationFn: (apply: boolean) =>
      apiFetch<GridPlan>(`/api/seasons/${season.id}/schedule/grid`, {
        method: 'POST',
        json: {
          start: start ? `${start}:00` : null,
          intervalMinutes: Number(interval) || 0,
          simultaneous: Number(simultaneous) || 1,
          periodEnd: periodEnd ? `${periodEnd}:00` : null,
          apply,
        },
      }),
    onSuccess: async (plan) => {
      if (plan.applied) await queryClient.invalidateQueries({ queryKey: matchesKey(season.id) });
    },
  });
  const plan = run.data;

  return (
    <Card className="flex flex-col gap-3" data-testid="grid-panel">
      <h3 className="flex items-center gap-2 font-display font-semibold">
        <LayoutGrid aria-hidden="true" className="size-4" />
        <Hint label="Grade do tiro curto">
          {`Monta os horários de todas as partidas sem resultado: ninguém joga duas ao mesmo tempo e a ordem das rodadas é mantida. Cada partida dura ${String(season.schedule.matchMinutes)} min (com a entrada na sala).`}
        </Hint>
      </h3>
      <form
        className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4"
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          run.mutate(false);
        }}
      >
        <Field label="Início" htmlFor="grid-start" error={fieldError(run.error, 'start')}>
          <TextInput
            id="grid-start"
            type="datetime-local"
            value={start}
            onChange={(e) => setStart(e.target.value)}
          />
        </Field>
        <Field
          label={
            <Hint label="Intervalo (min)">
              {`Pausa entre uma leva de partidas e a próxima. Máximo: ${String(season.schedule.maxIntervalMinutes)} min.`}
            </Hint>
          }
          htmlFor="grid-interval"
          error={fieldError(run.error, 'intervalMinutes')}
        >
          <TextInput
            id="grid-interval"
            inputMode="numeric"
            value={interval}
            onChange={(e) => setInterval(e.target.value)}
          />
        </Field>
        <Field
          label={<Hint label="Simultâneos">Partidas ao mesmo tempo (salas ou consoles disponíveis).</Hint>}
          htmlFor="grid-simultaneous"
          error={fieldError(run.error, 'simultaneous')}
        >
          <TextInput
            id="grid-simultaneous"
            inputMode="numeric"
            value={simultaneous}
            onChange={(e) => setSimultaneous(e.target.value)}
          />
        </Field>
        <Field
          label={<Hint label="Terminar até">Opcional. Horário limite do evento.</Hint>}
          htmlFor="grid-end"
          error={fieldError(run.error, 'periodEnd')}
        >
          <TextInput
            id="grid-end"
            type="datetime-local"
            value={periodEnd}
            onChange={(e) => setPeriodEnd(e.target.value)}
          />
        </Field>
        <div className="flex flex-wrap gap-2 sm:col-span-2 lg:col-span-4">
          <Button type="submit" variant="outline" disabled={!start || run.isPending}>
            Ver grade
          </Button>
          <Button onClick={() => run.mutate(true)} disabled={!start || run.isPending || plan?.fits === false}>
            Aplicar horários
          </Button>
        </div>
      </form>
      <ErrorMessage error={run.error} />
      {plan ? (
        <div className="flex flex-col gap-2 text-sm" data-testid="grid-result">
          <p className={plan.fits ? 'text-success' : 'text-warning'}>
            {plan.fits ? 'Cabe no período.' : 'Não cabe.'} Termina às {hourOnly.format(new Date(plan.end))}
            {plan.applied ? ' · horários aplicados.' : '.'}
          </p>
          {plan.issues.map((issue) => (
            <p key={issue} className="text-warning">
              {issue}
            </p>
          ))}
          <ol className="flex flex-col gap-1">
            {plan.slots.map((slot) => (
              <li key={slot.number} className="rounded-lg bg-charcoal-900 px-3 py-1.5">
                <span className="font-medium text-gold-300">{hourOnly.format(new Date(slot.start))}</span>{' '}
                {slot.matches.map((m) => `${m.home} x ${m.away}`).join(' · ')}
              </li>
            ))}
          </ol>
        </div>
      ) : null}
    </Card>
  );
}
