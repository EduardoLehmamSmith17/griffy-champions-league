import {
  formatScore,
  matchSections,
  matchStateLabels,
  resultEventLabels,
  tieBreakerLabels,
  type PublicMatch,
  type PublicSeason,
} from '@griffy/contracts';
import { Badge, Card, EmptyState, Hint, PageHeader } from '@griffy/ui';
import { useCurrentSeason, useMatches, useStandings } from './data';
import type { PublicPage } from './navigation';

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});
const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

/** Season shown on Jogos/Tabelas: the current one, otherwise the most recent published. */
function useShownSeason() {
  const { manifest, seasons, current } = useCurrentSeason();
  return { manifest, seasons, season: current ?? seasons.data?.seasons[0] ?? null };
}

/** Names and clubs come from seasons.json (only public, non-demo entrants). */
function entrantNames(season: PublicSeason) {
  const names = new Map<string, { name: string; club: string | null }>();
  for (const division of season.divisions)
    for (const e of division.entrants) names.set(e.participantId, { name: e.displayName, club: e.club });
  return names;
}

function Loading({ page, what }: { page: PublicPage; what: string }) {
  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <p className="text-sm text-charcoal-300" role="status">
        Carregando {what}…
      </p>
    </>
  );
}

function Empty({ page, failed }: { page: PublicPage; failed: boolean }) {
  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <EmptyState
        icon={page.icon}
        title={failed ? 'Não foi possível carregar os dados' : page.emptyTitle}
        description="Os jogos aparecem aqui depois do sorteio oficial e da geração do calendário."
      />
    </>
  );
}

export function GamesPage({ page }: { page: PublicPage }) {
  const { manifest, seasons, season } = useShownSeason();
  const matches = useMatches();
  if (manifest.isPending || seasons.isPending || matches.isPending)
    return <Loading page={page} what="jogos" />;
  const list = season ? (matches.data?.matches ?? []).filter((m) => m.seasonId === season.id) : [];
  if (!season || list.length === 0) return <Empty page={page} failed={matches.isError || seasons.isError} />;

  const names = entrantNames(season);
  return (
    <>
      <PageHeader
        eyebrow={season.gameVersion}
        title={`${page.label} · ${season.name}`}
        description={season.edition}
      />
      <div className="flex flex-col gap-6">
        {season.divisions.map((division) => {
          const games = list.filter((m) => m.divisionId === division.id);
          if (games.length === 0) return null;
          const sections = matchSections(games);
          return (
            <section key={division.id} className="flex flex-col gap-3">
              <h2 className="font-display text-xl font-semibold">{division.name}</h2>
              {sections.map((section) => (
                <Card
                  key={section.key}
                  className={section.knockout ? 'flex flex-col gap-1 border-gold-700' : 'flex flex-col gap-1'}
                >
                  <h3 className="text-sm font-semibold uppercase tracking-wider text-charcoal-300">
                    {section.title}
                  </h3>
                  <ul className="flex flex-col divide-y divide-charcoal-800">
                    {section.matches.map((m) => (
                      <GameRow key={m.id} match={m} names={names} />
                    ))}
                  </ul>
                </Card>
              ))}
            </section>
          );
        })}
      </div>
    </>
  );
}

function GameRow({ match, names }: { match: PublicMatch; names: ReturnType<typeof entrantNames> }) {
  const home = names.get(match.homeId);
  const away = names.get(match.awayId);
  const corrected = match.history.filter((e) => e.publicReason);
  return (
    <li className="flex flex-col gap-1 py-2" data-testid="game">
      <div className="flex flex-col gap-2 md:flex-row md:items-center md:gap-3">
        {match.group ? <Badge className="self-start md:self-auto">Grupo {match.group}</Badge> : null}
        {match.tieId && match.leg > 1 ? <Badge className="self-start md:self-auto">Volta</Badge> : null}
        <div className="grid flex-1 grid-cols-[1fr_auto_1fr] items-center gap-2">
          <span className="min-w-0 text-right">
            <span className="block truncate font-medium">{home?.name ?? 'Jogador'}</span>
            {home?.club ? (
              <span className="block truncate text-xs text-charcoal-400">{home.club}</span>
            ) : null}
          </span>
          <span className="min-w-14 text-center font-display text-lg font-bold text-gold-300">
            {match.state === 'Voided' ? '—' : formatScore(match)}
          </span>
          <span className="min-w-0">
            <span className="block truncate font-medium">{away?.name ?? 'Jogador'}</span>
            {away?.club ? (
              <span className="block truncate text-xs text-charcoal-400">{away.club}</span>
            ) : null}
          </span>
        </div>
        <span className="flex items-center justify-end gap-2">
          <Badge className={match.state === 'Scheduled' ? '' : 'border-gold-600 text-gold-300'}>
            {matchStateLabels[match.state]}
          </Badge>
          {match.deadline && match.state === 'Scheduled' ? (
            <span className="text-xs text-charcoal-400">até {dateOnly(match.deadline)}</span>
          ) : null}
        </span>
      </div>
      {corrected.length > 0 ? (
        <details className="text-xs text-charcoal-300">
          <summary className="cursor-pointer">Histórico público ({corrected.length})</summary>
          <ul className="mt-1 flex flex-col gap-1">
            {corrected.map((e) => (
              <li key={e.sequence}>
                {resultEventLabels[e.type]} · {dateTime.format(new Date(e.recordedAt))} — {e.publicReason}
              </li>
            ))}
          </ul>
        </details>
      ) : null}
    </li>
  );
}

export function TablesPage({ page }: { page: PublicPage }) {
  const { manifest, seasons, season } = useShownSeason();
  const standings = useStandings();
  if (manifest.isPending || seasons.isPending || standings.isPending)
    return <Loading page={page} what="tabelas" />;
  const tables = season ? (standings.data?.tables ?? []).filter((t) => t.seasonId === season.id) : [];
  const penalties = season ? (standings.data?.penalties ?? []).filter((x) => x.seasonId === season.id) : [];
  if (!season || tables.length === 0)
    return <Empty page={page} failed={standings.isError || seasons.isError} />;

  const names = entrantNames(season);
  const divisionName = new Map(season.divisions.map((d) => [d.id, d.name]));
  return (
    <>
      <PageHeader
        eyebrow={season.gameVersion}
        title={`${page.label} · ${season.name}`}
        description={season.edition}
      />
      <p className="mb-4 text-sm text-charcoal-300">
        Critérios: {season.rules.tieBreakers.map((t) => tieBreakerLabels[t]).join(' → ')}. WO conta como
        resultado.
      </p>
      <div className="grid gap-4 lg:grid-cols-2">
        {tables.map((t) => (
          <Card key={`${t.divisionId}-${t.group ?? ''}`} className="overflow-x-auto p-0">
            <h2 className="px-4 pt-3 font-display font-semibold">
              {divisionName.get(t.divisionId) ?? 'Divisão'}
              {t.group ? ` · Grupo ${t.group}` : ''}
            </h2>
            <table className="w-full text-left text-sm">
              <thead className="text-xs uppercase tracking-wider text-charcoal-400">
                <tr>
                  <th className="px-3 py-2">#</th>
                  <th className="px-3 py-2">Jogador</th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="P">Pontos</Hint>
                  </th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="J">Jogos</Hint>
                  </th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="V">Vitórias</Hint>
                  </th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="E">Empates</Hint>
                  </th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="D">Derrotas</Hint>
                  </th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="GP">Gols pró</Hint>
                  </th>
                  <th className="px-2 py-2 text-right">
                    <Hint label="SG">Saldo de gols</Hint>
                  </th>
                </tr>
              </thead>
              <tbody>
                {t.rows.map((r) => (
                  <tr
                    key={r.participantId}
                    className="border-t border-charcoal-800"
                    data-testid="standing-row"
                  >
                    <td className="px-3 py-2">{r.position}</td>
                    <td className="px-3 py-2">
                      {names.get(r.participantId)?.name ?? 'Jogador'}
                      {r.unresolvedTie && r.played > 0 ? (
                        <Badge className="ml-2">empate sem critério</Badge>
                      ) : null}
                    </td>
                    <td className="px-2 py-2 text-right font-semibold text-gold-300">
                      {r.points}
                      {r.penaltyPoints > 0 ? (
                        <span className="ml-1 text-xs font-normal text-danger">(−{r.penaltyPoints})</span>
                      ) : null}
                    </td>
                    <td className="px-2 py-2 text-right">{r.played}</td>
                    <td className="px-2 py-2 text-right">{r.wins}</td>
                    <td className="px-2 py-2 text-right">{r.draws}</td>
                    <td className="px-2 py-2 text-right">{r.losses}</td>
                    <td className="px-2 py-2 text-right">{r.goalsFor}</td>
                    <td className="px-2 py-2 text-right">{r.goalDifference}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Card>
        ))}
      </div>
      {penalties.length > 0 ? (
        <Card className="mt-6 flex flex-col gap-2">
          <h2 className="font-display text-lg font-semibold">Punições</h2>
          <ul className="flex flex-col gap-1 text-sm text-charcoal-300" data-testid="penalties">
            {penalties.map((x) => (
              <li key={`${x.participantId}-${x.createdAt}`}>
                <span className="font-medium text-ivory">
                  {names.get(x.participantId)?.name ?? 'Jogador'}
                </span>
                : −{x.points} pontos — {x.publicReason}
              </li>
            ))}
          </ul>
        </Card>
      ) : null}
    </>
  );
}

/** Public corrections history (Transparência): every correction, WO and void with its public reason. */
export function CorrectionsHistory() {
  const { season } = useShownSeason();
  const matches = useMatches();
  if (!season || !matches.data) return null;
  const names = entrantNames(season);
  const events = matches.data.matches
    .filter((m) => m.seasonId === season.id)
    .flatMap((m) => m.history.filter((e) => e.publicReason).map((e) => ({ match: m, event: e })))
    .sort((a, b) => b.event.recordedAt.localeCompare(a.event.recordedAt));

  return (
    <Card className="flex flex-col gap-3">
      <h2 className="font-display text-lg font-semibold">Histórico de correções</h2>
      {events.length === 0 ? (
        <p className="text-sm text-charcoal-300">Nenhuma correção, WO ou anulação até agora.</p>
      ) : (
        <ul className="flex flex-col gap-2 text-sm">
          {events.map(({ match, event }) => (
            <li key={`${match.id}-${String(event.sequence)}`} data-testid="correction">
              <span className="font-medium">
                {names.get(match.homeId)?.name ?? 'Jogador'} x {names.get(match.awayId)?.name ?? 'Jogador'}
              </span>{' '}
              · {resultEventLabels[event.type]}
              {event.homeGoals != null
                ? ` (${String(event.homeGoals)} x ${String(event.awayGoals)})`
                : ''} · {dateTime.format(new Date(event.recordedAt))}
              <span className="block text-charcoal-300">Motivo: {event.publicReason}</span>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
