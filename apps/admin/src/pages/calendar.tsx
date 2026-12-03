import { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CalendarPlus,
  Camera,
  ClipboardList,
  Link2,
  Pencil,
  RotateCcw,
  Swords,
  Trophy,
  UserX,
} from 'lucide-react';
import {
  formatScore,
  matchSections,
  restingInRound,
  matchStateLabels,
  resultEventLabels,
  type PublicBracketTie,
} from '@griffy/contracts';
import { ClosingForm, ExcludeForm, ReopenForm } from './closing';
import { MatchSchedule, ShortTournamentGrid } from './schedule';
import { IndividualStatsPanel, SheetForm } from './sheets';
import {
  Avatar,
  Badge,
  Button,
  Card,
  EmptyState,
  Field,
  Hint,
  PageHeader,
  Select,
  Tabs,
  TextInput,
  BracketTree,
  StandingsTable,
  unknownPerson,
  type Person,
} from '@griffy/ui';
import { apiFetch, apiObjectUrl, fieldError, publicDataUrl, uploadFile } from '../api';
import { ErrorMessage, Loading, Panel } from '../components';
import type { AdminPage } from '../navigation';
import { ScoreReader } from '../ocr/ScoreReader';
import { sheetsKey, useClubs, useParticipants, useSeasons } from '../queries';
import {
  seasonStatusLabels,
  type Match,
  type MatchSheet,
  type MatchSide,
  type Season,
  type StandingTable,
} from '../types';

const matchesKey = (seasonId: string) => ['matches', seasonId] as const;
const standingsKey = (seasonId: string) => ['standings', seasonId] as const;
const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});
const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

/**
 * Calendar and results (PROMPT 05): fixtures from the confirmed draw, results as immutable events (launch,
 * correct with public reason, WO, void), private evidence and standings always derived from official results.
 */
export function CalendarPage({ page }: { page: AdminPage }) {
  const seasons = useSeasons();
  const [seasonId, setSeasonId] = useState('');
  const eligible = (seasons.data ?? []).filter((s) => ['InProgress', 'Finished'].includes(s.status));
  const selected = seasonId || eligible[0]?.id || '';

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      {seasons.isPending ? <Loading what="campeonatos" /> : null}
      <ErrorMessage error={seasons.error} />
      {seasons.data && eligible.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="O calendário é gerado depois do sorteio oficial confirmado (tela Sorteio)."
        />
      ) : null}
      {eligible.length > 0 ? (
        <>
          <Field label="Campeonato" htmlFor="calendar-season" className="mb-6 max-w-md">
            <Select id="calendar-season" value={selected} onChange={(e) => setSeasonId(e.target.value)}>
              {eligible.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name} · {s.edition} — {seasonStatusLabels[s.status]}
                </option>
              ))}
            </Select>
          </Field>
          {selected ? <SeasonCalendar key={selected} seasonId={selected} /> : null}
        </>
      ) : null}
    </>
  );
}

function SeasonCalendar({ seasonId }: { seasonId: string }) {
  const queryClient = useQueryClient();
  const season = useQuery({
    queryKey: ['season', seasonId],
    queryFn: () => apiFetch<Season>(`/api/seasons/${seasonId}`),
  });
  const matches = useQuery({
    queryKey: matchesKey(seasonId),
    queryFn: () => apiFetch<Match[]>(`/api/seasons/${seasonId}/matches`),
  });
  const [tab, setTab] = useState<'games' | 'table' | 'individual'>('games');
  const [editing, setEditing] = useState<string | null>(null);
  const [sheetOf, setSheetOf] = useState<string | null>(null);
  // D17: match sheets only exist when the Clubs championship turned individual statistics on.
  const statsOn = season.data?.clubsRules?.individualStats === true;
  const sheets = useQuery({
    queryKey: sheetsKey(seasonId),
    queryFn: () => apiFetch<MatchSheet[]>(`/api/seasons/${seasonId}/sheets`),
    enabled: statsOn,
  });
  const [closing, setClosing] = useState<'close' | 'reopen' | 'exclude' | null>(null);
  const knockout = useMutation({
    meta: { success: 'knockoutGenerated' },
    mutationFn: (divisionId: string) =>
      apiFetch<Match[]>(`/api/seasons/${seasonId}/divisions/${divisionId}/knockout`, { method: 'POST' }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: matchesKey(seasonId) });
    },
  });

  const generate = useMutation({
    meta: { success: 'fixturesGenerated' },
    mutationFn: (divisionId: string) =>
      apiFetch<Match[]>(`/api/seasons/${seasonId}/divisions/${divisionId}/fixtures`, { method: 'POST' }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: matchesKey(seasonId) });
      await queryClient.invalidateQueries({ queryKey: standingsKey(seasonId) });
      await queryClient.invalidateQueries({ queryKey: ['dashboard'] });
    },
  });

  if (season.isPending || matches.isPending) return <Loading what="calendário" />;
  if (season.isError) return <ErrorMessage error={season.error} />;
  if (matches.isError) return <ErrorMessage error={matches.error} />;

  const editable = season.data.status === 'InProgress';
  const current = matches.data.find((m) => m.id === editing);
  const sheetMatch = matches.data.find((m) => m.id === sheetOf);
  const sheetsByMatch = new Map((sheets.data ?? []).map((s) => [s.matchId, s]));

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-center justify-end gap-2">
        {season.data.status === 'InProgress' && matches.data.length > 0 ? (
          <Button variant="ghost" onClick={() => setClosing('exclude')}>
            <UserX aria-hidden="true" className="size-4" /> Excluir jogador
          </Button>
        ) : null}
        {season.data.status === 'InProgress' && matches.data.length > 0 ? (
          <Button variant="outline" onClick={() => setClosing('close')}>
            <Trophy aria-hidden="true" className="size-4" /> Encerrar campeonato
          </Button>
        ) : null}
        {season.data.status === 'Finished' ? (
          <Button variant="ghost" onClick={() => setClosing('reopen')}>
            <RotateCcw aria-hidden="true" className="size-4" /> Reabrir
          </Button>
        ) : null}
      </div>
      <Tabs
        label="Calendário"
        active={tab}
        onChange={setTab}
        tabs={[
          { id: 'games', label: 'Jogos' },
          { id: 'table', label: 'Tabela' },
          ...(statsOn ? [{ id: 'individual' as const, label: 'Destaques' }] : []),
        ]}
      />
      {tab === 'table' ? <Standings season={season.data} matches={matches.data} /> : null}
      {tab === 'individual' && statsOn ? (
        <IndividualStatsPanel season={season.data} matches={matches.data} />
      ) : null}
      {tab === 'games' &&
      editable &&
      season.data.eventType === 'ShortTournament' &&
      matches.data.some((m) => m.state === 'Scheduled') ? (
        <ShortTournamentGrid season={season.data} />
      ) : null}
      {tab === 'games'
        ? season.data.divisions.map((division) => {
            const list = matches.data.filter((m) => m.divisionId === division.id);
            return (
              <section key={division.id} className="flex flex-col gap-4">
                <div className="flex flex-wrap items-center justify-between gap-3">
                  <h2 className="font-display text-xl font-semibold">{division.name}</h2>
                  {list.length === 0 && editable ? (
                    <Button onClick={() => generate.mutate(division.id)} disabled={generate.isPending}>
                      <CalendarPlus aria-hidden="true" className="size-4" /> Gerar calendário
                    </Button>
                  ) : null}
                  {editable &&
                  division.config.format === 'GroupsThenKnockout' &&
                  list.length > 0 &&
                  !list.some((m) => m.stage === 'Knockout') ? (
                    <Button
                      onClick={() => knockout.mutate(division.id)}
                      disabled={knockout.isPending || list.some((m) => m.state === 'Scheduled')}
                    >
                      <Swords aria-hidden="true" className="size-4" /> Gerar mata-mata
                    </Button>
                  ) : null}
                  {editable &&
                  division.config.format === 'GroupsThenKnockout' &&
                  !list.some((m) => m.stage === 'Knockout') &&
                  list.some((m) => m.state === 'Scheduled') ? (
                    <span className="text-xs text-charcoal-400">
                      O mata-mata libera quando todos os jogos dos grupos tiverem resultado.
                    </span>
                  ) : null}
                </div>
                {list.length === 0 ? (
                  <p className="text-sm text-charcoal-400">
                    Sem partidas ainda. Os grupos do sorteio já aparecem na aba Tabela; o calendário segue
                    esses grupos (ou pontos corridos).
                  </p>
                ) : (
                  <Rounds
                    season={season.data}
                    matches={list}
                    onEdit={editable ? setEditing : undefined}
                    sheets={statsOn ? sheetsByMatch : undefined}
                    onSheet={statsOn && editable ? setSheetOf : undefined}
                  />
                )}
              </section>
            );
          })
        : null}
      <ErrorMessage error={generate.error ?? knockout.error} />
      {closing === 'close' ? <ClosingForm seasonId={seasonId} onClose={() => setClosing(null)} /> : null}
      {closing === 'reopen' ? <ReopenForm seasonId={seasonId} onClose={() => setClosing(null)} /> : null}
      {closing === 'exclude' ? (
        <ExcludeForm
          seasonId={seasonId}
          players={[
            ...new Map(
              matches.data.flatMap((m) => [m.home, m.away]).map((p) => [p.participantId, p.name]),
            ).entries(),
          ]
            .map(([id, name]) => ({ id, name }))
            .sort((a, b) => a.name.localeCompare(b.name, 'pt-BR'))}
          onClose={() => setClosing(null)}
        />
      ) : null}
      {current ? (
        <ResultForm key={current.id} seasonId={seasonId} match={current} onClose={() => setEditing(null)} />
      ) : null}
      {sheetMatch ? (
        <SheetForm
          key={sheetMatch.id}
          season={season.data}
          match={sheetMatch}
          sheet={sheetsByMatch.get(sheetMatch.id) ?? null}
          onClose={() => setSheetOf(null)}
        />
      ) : null}
    </div>
  );
}

function Rounds({
  season,
  matches,
  onEdit,
  sheets,
  onSheet,
}: {
  season: Season;
  matches: Match[];
  onEdit: ((id: string) => void) | undefined;
  /** D17: sheets by match id (only when individual statistics are on). */
  sheets?: Map<string, MatchSheet> | undefined;
  onSheet?: ((id: string) => void) | undefined;
}) {
  const names = new Map(
    matches.flatMap((m) => [m.home, m.away]).map((side) => [side.participantId, side.name]),
  );
  const fixtures = matches.map((m) => ({
    stage: m.stage,
    round: m.round,
    group: m.groupName,
    homeId: m.home.participantId,
    awayId: m.away.participantId,
  }));
  return (
    <div className="flex flex-col gap-4">
      {matchSections(matches).map((section) => {
        const games = section.matches;
        const deadline = games.find((g) => g.deadline)?.deadline;
        const resting = section.knockout ? [] : restingInRound(fixtures, games[0]?.round ?? 0);
        return (
          <Card
            key={section.key}
            className={section.knockout ? 'flex flex-col gap-2 border-gold-700' : 'flex flex-col gap-2'}
          >
            <h3 className="flex flex-wrap items-baseline gap-2 text-sm font-semibold uppercase tracking-wider text-charcoal-300">
              {section.title}
              {deadline ? (
                <span className="text-xs font-normal normal-case">prazo {dateOnly(deadline)}</span>
              ) : null}
            </h3>
            {resting.length > 0 ? (
              <p className="text-xs text-charcoal-400" data-testid="resting">
                Folga nesta rodada: {resting.map((id) => names.get(id) ?? 'Jogador').join(', ')}
              </p>
            ) : null}
            <ul className="flex flex-col divide-y divide-charcoal-800">
              {games.map((m) => (
                <li key={m.id} className="flex flex-col gap-2 py-3">
                  <div className="flex flex-col gap-2 md:flex-row md:items-center md:gap-3">
                    {m.groupName ? (
                      <Badge className="self-start md:self-auto">Grupo {m.groupName}</Badge>
                    ) : null}
                    {m.legs > 1 ? (
                      <Badge className="self-start md:self-auto">{m.leg === 1 ? 'Ida' : 'Volta'}</Badge>
                    ) : null}
                    <div className="grid flex-1 grid-cols-[1fr_auto_1fr] items-center gap-2">
                      <Side side={m.home} align="right" />
                      <span className="min-w-14 text-center font-display text-lg font-bold text-gold-300">
                        {formatScore({ ...m, homeId: m.home.participantId, state: m.state })}
                      </span>
                      <Side side={m.away} align="left" />
                    </div>
                    <span className="flex items-center justify-end gap-2">
                      <Badge className={m.state === 'Scheduled' ? '' : 'border-gold-600 text-gold-300'}>
                        {matchStateLabels[m.state]}
                      </Badge>
                      {m.evidence.length > 0 ? (
                        <Camera aria-label="Tem evidência" className="size-4 text-charcoal-400" />
                      ) : null}
                      {sheets?.get(m.id) ? (
                        <Badge
                          className={sheets.get(m.id)?.consistent ? '' : 'border-red-500 text-red-300'}
                          data-testid="sheet-badge"
                        >
                          {sheets.get(m.id)?.consistent ? 'Súmula' : 'Súmula diverge'}
                        </Badge>
                      ) : null}
                      {onSheet && m.state === 'Confirmed' ? (
                        <Button
                          variant="ghost"
                          onClick={() => onSheet(m.id)}
                          aria-label={`Súmula: ${m.home.name} x ${m.away.name}`}
                        >
                          <ClipboardList aria-hidden="true" className="size-4" /> Súmula
                        </Button>
                      ) : null}
                      {onEdit ? (
                        <Button
                          variant="ghost"
                          onClick={() => onEdit(m.id)}
                          aria-label={`Resultado: ${m.home.name} x ${m.away.name}`}
                        >
                          <Pencil aria-hidden="true" className="size-4" />{' '}
                          {m.state === 'Scheduled' ? 'Lançar' : 'Editar'}
                        </Button>
                      ) : null}
                    </span>
                  </div>
                  <MatchSchedule season={season} match={m} editable={!!onEdit} />
                </li>
              ))}
            </ul>
          </Card>
        );
      })}
    </div>
  );
}

function Side({ side, align }: { side: MatchSide; align: 'left' | 'right' }) {
  // Photo with the club crest (requested on 30/11/2026), name, club and platform.
  return (
    <span
      className={`flex min-w-0 items-center gap-2 ${align === 'right' ? 'flex-row-reverse text-right' : ''}`}
    >
      <span className="relative hidden shrink-0 sm:block">
        <Avatar name={side.name} src={publicDataUrl(side.photoPath)} className="size-9 text-xs" />
        {side.crestPath ? (
          <img
            src={publicDataUrl(side.crestPath) ?? ''}
            alt={side.club ? `Escudo do ${side.club}` : 'Escudo'}
            className="absolute -bottom-1 -right-1 size-5 rounded-full bg-charcoal-900 object-contain p-0.5"
          />
        ) : null}
      </span>
      <span className="flex min-w-0 flex-col leading-tight">
        <span className="truncate font-medium">{side.name}</span>
        <span className="truncate text-xs text-charcoal-400">
          {side.club ?? 'sem clube'} · {side.platform}
        </span>
      </span>
    </span>
  );
}

type Mode = 'score' | 'walkover' | 'penalty' | 'void';
type Penalty = 'antiGame' | 'disconnect' | 'collusion';

/** One modal saves everything (result + evidence) and closes. Every change is a new event in the history. */
function ResultForm({ seasonId, match, onClose }: { seasonId: string; match: Match; onClose: () => void }) {
  const queryClient = useQueryClient();
  const hasResult = match.state === 'Confirmed' || match.state === 'Walkover';
  const [mode, setMode] = useState<Mode>('score');
  const [home, setHome] = useState(match.homeGoals?.toString() ?? '');
  const [away, setAway] = useState(match.awayGoals?.toString() ?? '');
  const [shootout, setShootout] = useState(match.shootoutWinnerId ?? '');
  const [reason, setReason] = useState('');
  const [note, setNote] = useState('');
  const [winner, setWinner] = useState(match.home.participantId);
  const [penalty, setPenalty] = useState<Penalty>('antiGame');
  const [photo, setPhoto] = useState<File | null>(null);
  const [link, setLink] = useState('');
  // D13: Ultimate Team championships keep a private squad screenshot per player (checks the squad rules).
  const seasons = useSeasons();
  const ultimateTeam = seasons.data?.find((s) => s.id === seasonId)?.modality === 'UltimateTeam';
  const [squads, setSquads] = useState<Record<string, File>>({});
  const level = home !== '' && home === away;
  const knockout = match.stage === 'Knockout';
  const decidingLeg = knockout && match.leg === match.legs;
  const canShootout = decidingLeg && (level || match.legs > 1);
  const needsReason = mode !== 'score' || hasResult;

  const save = useMutation({
    meta: {
      success:
        mode === 'walkover'
          ? 'walkoverApplied'
          : mode === 'void'
            ? 'matchVoided'
            : mode === 'penalty'
              ? 'punishmentApplied'
              : 'resultSaved',
    },
    mutationFn: async () => {
      const base = `/api/matches/${match.id}`;
      if (mode === 'score') {
        await apiFetch<Match>(`${base}/${hasResult ? 'correct' : 'confirm'}`, {
          method: 'POST',
          json: {
            homeGoals: Number(home),
            awayGoals: Number(away),
            shootoutWinnerId: canShootout && shootout ? shootout : null,
            publicReason: hasResult ? reason : null,
            privateNote: note.trim() || null,
          },
        });
      } else if (mode === 'walkover') {
        await apiFetch<Match>(`${base}/walkover`, {
          method: 'POST',
          json: { winnerId: winner, publicReason: reason },
        });
      } else if (mode === 'penalty') {
        await apiFetch<Match>(penalty === 'collusion' ? `${base}/collusion` : `${base}/anti-game`, {
          method: 'POST',
          json:
            penalty === 'collusion' ? { publicReason: reason } : { offenderId: winner, publicReason: reason },
        });
      } else {
        await apiFetch<Match>(`${base}/void`, { method: 'POST', json: { publicReason: reason } });
      }
      if (photo) await uploadFile<Match>(`${base}/evidence/photo`, photo);
      for (const [participantId, file] of Object.entries(squads))
        await uploadFile<Match>(`${base}/evidence/squad/${participantId}`, file);
      if (link.trim())
        await apiFetch<Match>(`${base}/evidence/link`, { method: 'POST', json: { url: link.trim() } });
    },
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: matchesKey(seasonId) }),
        queryClient.invalidateQueries({ queryKey: standingsKey(seasonId) }),
        queryClient.invalidateQueries({ queryKey: ['stats'] }),
        queryClient.invalidateQueries({ queryKey: ['dashboard'] }),
      ]);
      onClose();
    },
  });

  return (
    <Panel title={`${match.home.name} x ${match.away.name}`} onClose={onClose} size="lg">
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Tabs
          label="Tipo de lançamento"
          active={mode}
          onChange={setMode}
          tabs={[
            { id: 'score', label: hasResult ? 'Corrigir placar' : 'Placar' },
            { id: 'walkover', label: 'WO' },
            { id: 'penalty', label: 'Punição' },
            { id: 'void', label: 'Anular' },
          ]}
        />

        {mode === 'score' ? (
          <>
            <div className="grid grid-cols-2 gap-3">
              <Field
                label={`${match.home.name} (mandante)`}
                htmlFor="r-home"
                error={fieldError(save.error, 'score')}
              >
                <TextInput
                  id="r-home"
                  inputMode="numeric"
                  required
                  value={home}
                  onChange={(e) => setHome(e.target.value)}
                />
              </Field>
              <Field label={`${match.away.name} (visitante)`} htmlFor="r-away">
                <TextInput
                  id="r-away"
                  inputMode="numeric"
                  required
                  value={away}
                  onChange={(e) => setAway(e.target.value)}
                />
              </Field>
            </div>
            <p className="text-xs text-charcoal-400">Gols da prorrogação contam. Pênaltis não são gols.</p>
            {canShootout ? (
              <Field
                label={
                  match.legs > 1 ? 'Vencedor nos pênaltis (se o agregado empatar)' : 'Vencedor nos pênaltis'
                }
                htmlFor="r-shootout"
                error={fieldError(save.error, 'shootoutWinner')}
              >
                <Select id="r-shootout" value={shootout} onChange={(e) => setShootout(e.target.value)}>
                  <option value="">Sem disputa de pênaltis</option>
                  <option value={match.home.participantId}>{match.home.name}</option>
                  <option value={match.away.participantId}>{match.away.name}</option>
                </Select>
              </Field>
            ) : null}
            <Field
              label="Observação interna (opcional, nunca publicada)"
              htmlFor="r-note"
              error={fieldError(save.error, 'privateNote')}
            >
              <TextInput id="r-note" value={note} maxLength={500} onChange={(e) => setNote(e.target.value)} />
            </Field>
          </>
        ) : null}

        {mode === 'walkover' ? (
          <Field
            label={
              <Hint label="Vencedor do WO">
                O placar do WO vem das regras congeladas e conta na tabela, nas estatísticas e na carreira.
              </Hint>
            }
            htmlFor="r-winner"
          >
            <Select id="r-winner" value={winner} onChange={(e) => setWinner(e.target.value)}>
              <option value={match.home.participantId}>{match.home.name}</option>
              <option value={match.away.participantId}>{match.away.name}</option>
            </Select>
          </Field>
        ) : null}

        {mode === 'penalty' ? (
          <div className="flex flex-col gap-3">
            <Field label="Infração" htmlFor="r-penalty">
              <Select id="r-penalty" value={penalty} onChange={(e) => setPenalty(e.target.value as Penalty)}>
                <option value="antiGame">Segurar o resultado (anti-jogo): infrator perde por 1 x 0</option>
                <option value="disconnect">4ª queda de conexão: quem caiu perde por 1 x 0</option>
                <option value="collusion">
                  {match.stage === 'Knockout'
                    ? 'Resultado combinado: os dois são eliminados (repescagem dos melhores perdedores)'
                    : 'Resultado combinado: derrota dupla 0 x 3 e −3 pontos para os dois'}
                </option>
              </Select>
            </Field>
            {penalty !== 'collusion' ? (
              <Field label="Jogador punido" htmlFor="r-offender">
                <Select id="r-offender" value={winner} onChange={(e) => setWinner(e.target.value)}>
                  <option value={match.home.participantId}>{match.home.name}</option>
                  <option value={match.away.participantId}>{match.away.name}</option>
                </Select>
              </Field>
            ) : (
              <p className="text-sm text-charcoal-300">
                {match.stage === 'Knockout'
                  ? 'Os dois são eliminados. Quando a fase terminar, os 2 melhores perdedores jogam uma repescagem pela vaga.'
                  : 'Os dois perdem por 0 x 3 e cada um perde 3 pontos na tabela. Na reincidência, use "Excluir jogador" no calendário.'}
              </p>
            )}
            <p className="text-xs text-charcoal-400">
              Aplique só com provas (gravação). O motivo aparece no site.
            </p>
          </div>
        ) : null}

        {mode === 'void' ? (
          <p className="text-sm text-charcoal-300">
            A partida sai da tabela. O histórico continua visível com o motivo público.
          </p>
        ) : null}

        {needsReason ? (
          <Field
            label="Motivo público (aparece no histórico do site)"
            htmlFor="r-reason"
            error={fieldError(save.error, 'publicReason')}
          >
            <TextInput
              id="r-reason"
              required
              minLength={5}
              maxLength={500}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          </Field>
        ) : null}

        <fieldset className="flex flex-col gap-3 rounded-lg border border-charcoal-700 p-3">
          <legend className="px-1 text-sm font-medium">
            <Hint label="Evidência (privada)">
              Foto guardada por 1 ano, só no admin. Vídeo apenas por link. Nada disso é publicado.
            </Hint>
          </legend>
          <Field label="Foto do placar (PNG, JPEG ou WebP)" htmlFor="r-photo">
            <input
              id="r-photo"
              type="file"
              accept="image/png,image/jpeg,image/webp"
              className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
              onChange={(e) => setPhoto(e.target.files?.[0] ?? null)}
            />
          </Field>
          {photo && mode === 'score' ? (
            <ScoreReader
              file={photo}
              onScore={(h, a) => {
                setHome(String(h));
                setAway(String(a));
              }}
            />
          ) : null}
          {ultimateTeam
            ? [match.home, match.away].map((side) => (
                <Field
                  key={side.participantId}
                  label={`Print do elenco de ${side.name}`}
                  htmlFor={`r-squad-${side.participantId}`}
                >
                  <input
                    id={`r-squad-${side.participantId}`}
                    type="file"
                    accept="image/png,image/jpeg,image/webp"
                    className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-700 file:px-3 file:py-1.5 file:text-ivory"
                    onChange={(e) => {
                      const file = e.target.files?.[0];
                      setSquads((current) =>
                        Object.fromEntries([
                          ...Object.entries(current).filter(([id]) => id !== side.participantId),
                          ...(file ? [[side.participantId, file] as const] : []),
                        ]),
                      );
                    }}
                  />
                </Field>
              ))
            : null}
          <Field label="Link da gravação (https)" htmlFor="r-link" error={fieldError(save.error, 'url')}>
            <TextInput
              id="r-link"
              type="url"
              placeholder="https://"
              value={link}
              onChange={(e) => setLink(e.target.value)}
            />
          </Field>
          <EvidenceList match={match} />
        </fieldset>

        <History match={match} />
        <ErrorMessage error={save.error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            Cancelar
          </Button>
          <Button type="submit" variant={mode === 'void' ? 'danger' : 'primary'} disabled={save.isPending}>
            {save.isPending ? 'Salvando…' : mode === 'void' ? 'Anular partida' : 'Salvar'}
          </Button>
        </div>
      </form>
    </Panel>
  );
}

function EvidenceList({ match }: { match: Match }) {
  if (match.evidence.length === 0) return null;
  return (
    <ul className="flex flex-wrap gap-3">
      {match.evidence.map((e) => (
        <li key={e.id} className="text-xs text-charcoal-400">
          {e.isPhoto ? (
            <EvidencePhoto
              id={e.id}
              alt={
                e.kind === 'Squad'
                  ? `Elenco de ${e.participantId === match.home.participantId ? match.home.name : match.away.name}`
                  : e.kind === 'Sheet'
                    ? 'Print da súmula'
                    : 'Evidência do placar'
              }
            />
          ) : (
            <a
              href={e.url ?? '#'}
              target="_blank"
              rel="noopener noreferrer"
              className="flex items-center gap-1 text-gold-300 underline"
            >
              <Link2 aria-hidden="true" className="size-3" /> gravação
            </a>
          )}
          <span className="block">guardada até {dateTime.format(new Date(e.expiresAt))}</span>
        </li>
      ))}
    </ul>
  );
}

/** Private photo loaded with the local token (never a public URL). */
function EvidencePhoto({ id, alt }: { id: string; alt: string }) {
  const [url, setUrl] = useState<string | null>(null);
  useEffect(() => {
    let created: string | null = null;
    let active = true;
    void apiObjectUrl(`/api/evidence/${id}/image`).then((u) => {
      created = u;
      if (active) setUrl(u);
      else URL.revokeObjectURL(u);
    });
    return () => {
      active = false;
      if (created) URL.revokeObjectURL(created);
    };
  }, [id]);
  return url ? (
    <img src={url} alt={alt} title={alt} className="h-24 rounded border border-charcoal-700" />
  ) : null;
}

function History({ match }: { match: Match }) {
  if (match.events.length === 0) return null;
  return (
    <details className="rounded-lg border border-charcoal-700 p-3 text-sm">
      <summary className="cursor-pointer font-medium">Histórico ({match.events.length})</summary>
      <ol className="mt-2 flex flex-col gap-2">
        {match.events.map((e) => (
          <li key={e.sequence} className="text-charcoal-300">
            <span className="font-medium text-ivory">{resultEventLabels[e.type]}</span>
            {e.homeGoals != null ? ` · ${String(e.homeGoals)} x ${String(e.awayGoals)}` : ''} ·{' '}
            {dateTime.format(new Date(e.recordedAt))}
            {e.publicReason ? <span className="block text-xs">Motivo: {e.publicReason}</span> : null}
            {e.privateNote ? (
              <span className="block text-xs text-charcoal-400">Interno: {e.privateNote}</span>
            ) : null}
          </li>
        ))}
      </ol>
    </details>
  );
}

/**
 * Group tables come from the confirmed draw, so they show up (all zero) before the fixtures are generated. Photos and
 * clubs come from the match sides when there are matches, otherwise from the registrations (drawn clubs).
 */
function Standings({ season, matches }: { season: Season; matches: Match[] }) {
  const seasonId = season.id;
  const participants = useParticipants();
  const clubs = useClubs();
  const standings = useQuery({
    queryKey: standingsKey(seasonId),
    queryFn: () => apiFetch<StandingTable[]>(`/api/seasons/${seasonId}/standings`),
  });
  const bracket = useQuery({
    queryKey: ['bracket', seasonId, matches.length],
    queryFn: () =>
      apiFetch<{ divisionId: string; division: string; ties: PublicBracketTie[] }[]>(
        `/api/seasons/${seasonId}/bracket`,
      ),
  });
  // Photos and clubs come from the match sides already loaded for the calendar.
  const sides = new Map(matches.flatMap((m) => [m.home, m.away]).map((side) => [side.participantId, side]));
  const registrations = new Map(
    season.divisions.flatMap((d) => d.registrations).map((r) => [r.participantId, r.clubEditionId]),
  );
  const personOf = (id: string): Person => {
    const side = sides.get(id);
    if (side)
      return {
        name: side.name,
        photoUrl: publicDataUrl(side.photoPath),
        club: side.club,
        crestUrl: publicDataUrl(side.crestPath),
      };
    const participant = participants.data?.find((p) => p.id === id);
    if (!participant) return unknownPerson;
    const editionId = registrations.get(id);
    const club = editionId ? clubs.data?.find((c) => c.editions.some((e) => e.id === editionId)) : undefined;
    return {
      name: participant.displayName,
      photoUrl: publicDataUrl(participant.photoUrl),
      club: club?.name ?? null,
      crestUrl: publicDataUrl(club?.crestUrl),
    };
  };
  if (standings.isPending) return <Loading what="tabela" />;
  if (standings.isError) return <ErrorMessage error={standings.error} />;
  return (
    <div className="flex flex-col gap-6">
      {(bracket.data ?? [])
        .filter((d) => d.ties.length > 0)
        .map((d) => (
          <section key={d.divisionId} className="flex flex-col gap-3">
            <h3 className="font-display text-lg font-semibold">Mata-mata · {d.division}</h3>
            <BracketTree ties={d.ties} personOf={personOf} />
          </section>
        ))}
      <div className="grid gap-4 2xl:grid-cols-2">
        {standings.data.map((t) => (
          <StandingsTable
            key={`${t.divisionId}-${t.group ?? ''}`}
            title={`${t.division}${t.group ? ` · Grupo ${t.group}` : ''}`}
            rows={t.rows}
            personOf={personOf}
          />
        ))}
      </div>
    </div>
  );
}
