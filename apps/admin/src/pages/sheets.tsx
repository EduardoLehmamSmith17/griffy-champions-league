import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Plus, RotateCcw, Save, Trash2 } from 'lucide-react';
import { positionLabels } from '@griffy/contracts';
import { Badge, Button, Card, Checkbox, Field, Hint, Select, TextInput } from '@griffy/ui';
import { apiFetch, fieldError, uploadFile } from '../api';
import { sheetsKey } from '../queries';
import { ErrorMessage, Loading, Panel } from '../components';
import type {
  AllStar,
  IndividualStats,
  Match,
  MatchEligibility,
  MatchSheet,
  PlayerPosition,
  RosterEntry,
  Season,
  SheetLine,
} from '../types';

const statsKey = (seasonId: string) => ['individual-stats', seasonId] as const;
const positions: PlayerPosition[] = ['Goalkeeper', 'Defender', 'Midfielder', 'Forward'];

const useRoster = (seasonId: string) =>
  useQuery({
    queryKey: ['roster', seasonId],
    queryFn: () => apiFetch<RosterEntry[]>(`/api/seasons/${seasonId}/roster`),
  });

type Row = { selected: boolean; goals: string; assists: string; goalkeeper: boolean };

const count = (text: string) => (/^\d+$/.test(text.trim()) ? Number(text.trim()) : 0);

/**
 * D17 match sheet typed by the organizer: lineup (eligible players only), goals, assists, own goals, man of the
 * match and the print as private evidence. Goals + the opponent's own goals must add up to the score.
 */
export function SheetForm({
  season,
  match,
  sheet,
  onClose,
}: {
  season: Season;
  match: Match;
  sheet: MatchSheet | null;
  onClose: () => void;
}) {
  const queryClient = useQueryClient();
  const roster = useRoster(season.id);
  const eligibility = useQuery({
    queryKey: ['roster-eligibility', season.id],
    queryFn: () => apiFetch<MatchEligibility[]>(`/api/seasons/${season.id}/roster/eligibility`),
  });
  const [rows, setRows] = useState<Record<string, Row>>(() =>
    Object.fromEntries(
      (sheet?.lines ?? []).map((l) => [
        l.participantId,
        { selected: true, goals: String(l.goals), assists: String(l.assists), goalkeeper: l.goalkeeper },
      ]),
    ),
  );
  const [homeOwn, setHomeOwn] = useState(String(sheet?.homeOwnGoals ?? 0));
  const [awayOwn, setAwayOwn] = useState(String(sheet?.awayOwnGoals ?? 0));
  const [motm, setMotm] = useState(sheet?.manOfTheMatchId ?? '');
  const [print, setPrint] = useState<File | null>(null);

  const sides = [
    { teamId: match.home.participantId, name: match.home.name, score: match.homeGoals ?? 0, key: 'home' },
    { teamId: match.away.participantId, name: match.away.name, score: match.awayGoals ?? 0, key: 'away' },
  ];
  const lines: SheetLine[] = sides.flatMap((side) =>
    playersOf(side.teamId).flatMap((e) => {
      const row = rows[e.participantId];
      return row?.selected
        ? [
            {
              participantId: e.participantId,
              teamId: side.teamId,
              goals: count(row.goals),
              assists: count(row.assists),
              goalkeeper: row.goalkeeper,
            },
          ]
        : [];
    }),
  );

  function playersOf(teamId: string) {
    const eligible = new Set(
      eligibility.data?.find((e) => e.matchId === match.id && e.teamId === teamId)?.eligible ?? [],
    );
    return (roster.data ?? []).filter((e) => e.teamId === teamId && eligible.has(e.participantId));
  }

  const invalidate = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: sheetsKey(season.id) }),
      queryClient.invalidateQueries({ queryKey: statsKey(season.id) }),
      queryClient.invalidateQueries({ queryKey: ['matches', season.id] }),
    ]);

  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: async () => {
      await apiFetch<MatchSheet>(`/api/matches/${match.id}/sheet`, {
        method: 'PUT',
        json: {
          lines,
          homeOwnGoals: count(homeOwn),
          awayOwnGoals: count(awayOwn),
          manOfTheMatchId: motm && lines.some((l) => l.participantId === motm) ? motm : null,
        },
      });
      if (print) await uploadFile<Match>(`/api/matches/${match.id}/evidence/sheet`, print);
    },
    onSuccess: async () => {
      await invalidate();
      onClose();
    },
  });
  const remove = useMutation({
    meta: { success: 'deleted' },
    mutationFn: () => apiFetch<MatchSheet[]>(`/api/matches/${match.id}/sheet`, { method: 'DELETE' }),
    onSuccess: async () => {
      await invalidate();
      onClose();
    },
  });

  const set = (id: string, change: Partial<Row>) =>
    setRows((current) => ({
      ...current,
      [id]: {
        ...(current[id] ?? { selected: false, goals: '0', assists: '0', goalkeeper: false }),
        ...change,
      },
    }));

  return (
    <Panel title={`Súmula: ${match.home.name} x ${match.away.name}`} onClose={onClose} size="lg">
      {roster.isPending || eligibility.isPending ? <Loading what="elencos" /> : null}
      <ErrorMessage error={roster.error ?? eligibility.error} />
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        {sheet && !sheet.consistent ? (
          <p className="rounded-lg border border-red-500 p-3 text-sm text-red-300" role="alert">
            O placar mudou depois desta súmula. Ajuste os gols: até lá ela não entra nos rankings.
          </p>
        ) : null}
        {sides.map((side) => {
          const own = side.key === 'home' ? awayOwn : homeOwn;
          const total =
            lines.filter((l) => l.teamId === side.teamId).reduce((sum, l) => sum + l.goals, 0) + count(own);
          const players = playersOf(side.teamId);
          return (
            <fieldset
              key={side.teamId}
              className="flex flex-col gap-2 rounded-lg border border-charcoal-700 p-3"
              data-testid={`sheet-${side.key}`}
            >
              <legend className="px-1 font-display font-semibold">
                {side.name} · placar {side.score}{' '}
                <Badge
                  className={
                    total === side.score ? 'border-gold-600 text-gold-300' : 'border-red-500 text-red-300'
                  }
                >
                  súmula {total}
                </Badge>
              </legend>
              <ErrorMessage
                error={
                  fieldError(save.error, `${side.key}.goals`) ??
                  fieldError(save.error, `${side.key}.lines`) ??
                  fieldError(save.error, `${side.key}.assists`) ??
                  fieldError(save.error, `${side.key}.goalkeeper`)
                }
              />
              {players.length === 0 ? (
                <p className="text-sm text-charcoal-400">
                  Nenhum jogador elegível no elenco para esta partida.
                </p>
              ) : (
                <ul className="flex flex-col gap-2">
                  {players.map((e) => {
                    const row = rows[e.participantId];
                    return (
                      <li
                        key={e.participantId}
                        className="grid grid-cols-[1fr_auto] items-center gap-2 sm:grid-cols-[1fr_4rem_4rem_auto]"
                      >
                        <Checkbox
                          id={`sl-${e.participantId}`}
                          label={`${e.name} · ${positionLabels[e.position]}`}
                          checked={row?.selected ?? false}
                          onChange={(ev) => set(e.participantId, { selected: ev.target.checked })}
                        />
                        <TextInput
                          aria-label={`Gols de ${e.name}`}
                          inputMode="numeric"
                          placeholder="G"
                          disabled={!row?.selected}
                          value={row?.goals ?? '0'}
                          onChange={(ev) => set(e.participantId, { goals: ev.target.value })}
                        />
                        <TextInput
                          aria-label={`Assistências de ${e.name}`}
                          inputMode="numeric"
                          placeholder="A"
                          disabled={!row?.selected}
                          value={row?.assists ?? '0'}
                          onChange={(ev) => set(e.participantId, { assists: ev.target.value })}
                        />
                        <Checkbox
                          id={`sk-${e.participantId}`}
                          label="Goleiro"
                          disabled={!row?.selected}
                          checked={row?.goalkeeper ?? false}
                          onChange={(ev) => set(e.participantId, { goalkeeper: ev.target.checked })}
                        />
                      </li>
                    );
                  })}
                </ul>
              )}
              <Field
                label={
                  <Hint label="Gols contra do adversário">
                    Gol contra conta no placar, mas não na artilharia.
                  </Hint>
                }
                htmlFor={`own-${side.key}`}
              >
                <TextInput
                  id={`own-${side.key}`}
                  inputMode="numeric"
                  value={own}
                  onChange={(ev) => (side.key === 'home' ? setAwayOwn : setHomeOwn)(ev.target.value)}
                />
              </Field>
            </fieldset>
          );
        })}
        <Field
          label="Craque da partida"
          htmlFor="sheet-motm"
          error={fieldError(save.error, 'manOfTheMatchId')}
        >
          <Select id="sheet-motm" value={motm} onChange={(e) => setMotm(e.target.value)}>
            <option value="">Sem craque</option>
            {lines.map((l) => (
              <option key={l.participantId} value={l.participantId}>
                {roster.data?.find((e) => e.participantId === l.participantId)?.name ?? 'Jogador'}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Print da súmula (PNG, JPEG ou WebP)" htmlFor="sheet-print">
          <input
            id="sheet-print"
            type="file"
            accept="image/png,image/jpeg,image/webp"
            className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
            onChange={(e) => setPrint(e.target.files?.[0] ?? null)}
          />
        </Field>
        <ErrorMessage error={save.error ?? remove.error} />
        <div className="flex flex-wrap justify-end gap-2">
          {sheet ? (
            <Button type="button" variant="ghost" onClick={() => remove.mutate()} disabled={remove.isPending}>
              <Trash2 aria-hidden="true" className="size-4" /> Apagar súmula
            </Button>
          ) : null}
          <Button type="submit" disabled={save.isPending || lines.length === 0}>
            <Save aria-hidden="true" className="size-4" /> Salvar súmula
          </Button>
        </div>
      </form>
    </Panel>
  );
}

/** D17 rankings of the championship and the team of the championship (suggested, adjustable before publishing). */
export function IndividualStatsPanel({ season, matches }: { season: Season; matches: Match[] }) {
  const stats = useQuery({
    queryKey: statsKey(season.id),
    queryFn: () => apiFetch<IndividualStats>(`/api/seasons/${season.id}/individual-stats`),
  });
  const [editing, setEditing] = useState(false);
  if (stats.isPending) return <Loading what="destaques" />;
  if (stats.isError) return <ErrorMessage error={stats.error} />;
  const data = stats.data;
  const label = (id: string) => {
    const m = matches.find((x) => x.id === id);
    return m ? `${m.home.name} x ${m.away.name}` : 'Partida';
  };
  const top = (key: 'goals' | 'assists' | 'manOfTheMatch') =>
    [...data.players].filter((p) => p[key] > 0).sort((a, b) => b[key] - a[key] || a.matches - b.matches);

  return (
    <div className="flex flex-col gap-4" data-testid="individual-stats">
      {data.inconsistentMatchIds.length > 0 ? (
        <p className="rounded-lg border border-red-500 p-3 text-sm text-red-300" role="alert">
          Súmulas fora dos rankings (o placar mudou): {data.inconsistentMatchIds.map(label).join(', ')}.
        </p>
      ) : null}
      <div className="grid gap-4 md:grid-cols-2">
        <Ranking title="Artilharia" rows={top('goals').map((p) => [p.name, p.team, p.goals])} />
        <Ranking title="Assistências" rows={top('assists').map((p) => [p.name, p.team, p.assists])} />
        <Ranking
          title="Craque da partida"
          rows={top('manOfTheMatch').map((p) => [p.name, p.team, p.manOfTheMatch])}
        />
        <Ranking
          title="Goleiro menos vazado"
          hint="Média de gols sofridos por jogo como goleiro titular, com pelo menos metade dos jogos do time. Empate: quem jogou mais."
          rows={data.goalkeepers.map((g) => [
            g.name,
            `${g.team} · ${String(g.matches)} j`,
            g.average.toFixed(2),
          ])}
        />
      </div>
      <Card className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="font-display text-lg font-semibold">
            <Hint label="Seleção do campeonato">
              Sugestão 4-3-3 pela posição no elenco: mais vezes craque, depois gols + assistências, depois
              jogos. O goleiro é o menos vazado. Você pode ajustar antes de publicar.
            </Hint>
          </h3>
          <Badge>{data.selection ? 'Ajustada' : 'Sugestão'}</Badge>
        </div>
        {editing ? (
          <AllStarEditor
            season={season}
            initial={data.selection ?? data.suggestion}
            onDone={() => setEditing(false)}
          />
        ) : (
          <>
            <AllStarList players={data.selection ?? data.suggestion} />
            <div className="flex flex-wrap justify-end gap-2">
              {data.selection ? <ResetSelection seasonId={season.id} /> : null}
              <Button variant="outline" onClick={() => setEditing(true)}>
                Ajustar seleção
              </Button>
            </div>
          </>
        )}
      </Card>
    </div>
  );
}

function Ranking({ title, hint, rows }: { title: string; hint?: string; rows: (string | number)[][] }) {
  return (
    <Card className="flex flex-col gap-2">
      <h3 className="font-display text-lg font-semibold">
        {hint ? <Hint label={title}>{hint}</Hint> : title}
      </h3>
      {rows.length === 0 ? (
        <p className="text-sm text-charcoal-400">Sem números ainda.</p>
      ) : (
        <ol className="flex flex-col divide-y divide-charcoal-800 text-sm">
          {rows.slice(0, 10).map(([name, team, value], i) => (
            <li
              key={`${String(name)}-${String(i)}`}
              className="flex items-center justify-between gap-2 py-1.5"
            >
              <span className="min-w-0">
                {i + 1}. {name} <span className="text-xs text-charcoal-400">{team}</span>
              </span>
              <span className="font-display font-bold text-gold-300">{value}</span>
            </li>
          ))}
        </ol>
      )}
    </Card>
  );
}

function AllStarList({ players }: { players: AllStar[] }) {
  if (players.length === 0)
    return <p className="text-sm text-charcoal-400">Sem jogadores suficientes ainda.</p>;
  return (
    <ul className="grid gap-2 sm:grid-cols-2" aria-label="Seleção">
      {positions.flatMap((position) =>
        players
          .filter((p) => p.position === position)
          .map((p) => (
            <li
              key={p.participantId}
              className="flex items-center justify-between rounded-lg bg-charcoal-900 px-3 py-2 text-sm"
            >
              <span>{p.name}</span>
              <span className="text-xs text-charcoal-400">{positionLabels[p.position]}</span>
            </li>
          )),
      )}
    </ul>
  );
}

function ResetSelection({ seasonId }: { seasonId: string }) {
  const queryClient = useQueryClient();
  const reset = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<IndividualStats>(`/api/seasons/${seasonId}/individual-stats/all-stars`, { method: 'DELETE' }),
    onSuccess: (data) => queryClient.setQueryData(statsKey(seasonId), data),
  });
  return (
    <Button variant="ghost" onClick={() => reset.mutate()} disabled={reset.isPending}>
      <RotateCcw aria-hidden="true" className="size-4" /> Voltar à sugestão
    </Button>
  );
}

function AllStarEditor({
  season,
  initial,
  onDone,
}: {
  season: Season;
  initial: AllStar[];
  onDone: () => void;
}) {
  const queryClient = useQueryClient();
  const roster = useRoster(season.id);
  const [picks, setPicks] = useState(
    initial.map((p) => ({ participantId: p.participantId, position: p.position })),
  );
  const squad = [...new Map((roster.data ?? []).map((e) => [e.participantId, e.name])).entries()].sort(
    (a, b) => a[1].localeCompare(b[1], 'pt-BR'),
  );
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<IndividualStats>(`/api/seasons/${season.id}/individual-stats/all-stars`, {
        method: 'PUT',
        json: { players: picks.filter((p) => p.participantId) },
      }),
    onSuccess: (data) => {
      queryClient.setQueryData(statsKey(season.id), data);
      onDone();
    },
  });
  const update = (i: number, change: Partial<(typeof picks)[number]>) =>
    setPicks((current) => current.map((p, j) => (j === i ? { ...p, ...change } : p)));

  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(e) => {
        e.preventDefault();
        save.mutate();
      }}
    >
      <ul className="flex flex-col gap-2">
        {picks.map((p, i) => (
          <li key={i} className="grid grid-cols-[1fr_9rem_auto] items-center gap-2">
            <Select
              aria-label={`Jogador ${String(i + 1)}`}
              value={p.participantId}
              onChange={(e) => update(i, { participantId: e.target.value })}
            >
              <option value="">Escolha</option>
              {squad.map(([id, name]) => (
                <option key={id} value={id}>
                  {name}
                </option>
              ))}
            </Select>
            <Select
              aria-label={`Posição ${String(i + 1)}`}
              value={p.position}
              onChange={(e) => update(i, { position: e.target.value as PlayerPosition })}
            >
              {positions.map((pos) => (
                <option key={pos} value={pos}>
                  {positionLabels[pos]}
                </option>
              ))}
            </Select>
            <Button
              type="button"
              variant="ghost"
              aria-label="Tirar da seleção"
              onClick={() => setPicks((c) => c.filter((_, j) => j !== i))}
            >
              <Trash2 aria-hidden="true" className="size-4" />
            </Button>
          </li>
        ))}
      </ul>
      <ErrorMessage error={save.error} />
      <div className="flex flex-wrap justify-end gap-2">
        {picks.length < 11 ? (
          <Button
            type="button"
            variant="ghost"
            onClick={() => setPicks((c) => [...c, { participantId: '', position: 'Forward' }])}
          >
            <Plus aria-hidden="true" className="size-4" /> Jogador
          </Button>
        ) : null}
        <Button type="button" variant="ghost" onClick={onDone}>
          Cancelar
        </Button>
        <Button type="submit" disabled={save.isPending}>
          <Save aria-hidden="true" className="size-4" /> Salvar seleção
        </Button>
      </div>
    </form>
  );
}
