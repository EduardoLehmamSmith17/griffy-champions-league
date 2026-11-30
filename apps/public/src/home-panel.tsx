import { Crown } from 'lucide-react';
import { formatScore, type PublicDashboard, type PublicMatch } from '@griffy/contracts';
import {
  Avatar,
  Card,
  HighlightsGrid,
  PlayerChip,
  StandingsTable,
  StatTile,
  type PersonOf,
} from '@griffy/ui';
import { imageUrl, useDashboard, useMatches, usePeople, useSeasons, useStandings, useStats } from './data';

const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

/**
 * Home panel (PRD §9 + request of 30/11/2026): latest champion banner (photo, club crest, final and opponent), then
 * the current championship with its indicators, table summary and games. Only published numbers; empty states when
 * there is nothing yet.
 */
export function HomePanel() {
  const dashboard = useDashboard();
  const stats = useStats();
  const matches = useMatches();
  const standings = useStandings();
  const seasons = useSeasons();
  const current = dashboard.data?.currentSeason ?? null;
  const personOf = usePeople(current?.seasonId);

  if (!dashboard.data) return null;
  const { announcements, lastChampion } = dashboard.data;
  const block = stats.data?.seasons.find((s) => s.seasonId === current?.seasonId);
  const byId = new Map((matches.data?.matches ?? []).map((m) => [m.id, m]));
  const season = seasons.data?.seasons.find((s) => s.id === current?.seasonId);
  const tables = (standings.data?.tables ?? []).filter((t) => t.seasonId === current?.seasonId);

  return (
    <div className="mt-6 flex flex-col gap-6">
      {lastChampion ? <ChampionBanner champion={lastChampion} personOf={personOf} /> : null}
      {announcements.length > 0 ? (
        <section aria-label="Avisos" className="grid gap-3 md:grid-cols-2">
          {announcements.map((a) => (
            <Card key={a.id} className="border-gold-700" data-testid="announcement">
              <p className="font-semibold text-gold-300">{a.title}</p>
              <p className="mt-1 whitespace-pre-line text-sm text-charcoal-300">{a.body}</p>
            </Card>
          ))}
        </section>
      ) : null}
      {current ? (
        <>
          <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
            <StatTile label="Participantes" value={current.participants} />
            <StatTile
              label="Jogos"
              value={current.played}
              hint="Partidas com resultado oficial (WO incluído)."
            />
            <StatTile label="Pendentes" value={current.pending} hint="Partidas ainda sem resultado." />
            <StatTile label="Gols" value={current.goals} />
            <StatTile
              label="Média"
              value={current.averageGoals.toLocaleString('pt-BR')}
              hint="Gols por partida oficial."
            />
          </div>
          {block && block.highlights.matches > 0 ? (
            <HighlightsGrid highlights={block.highlights} personOf={personOf} />
          ) : null}
          {tables.length > 0 ? (
            <section className="flex flex-col gap-3">
              <h2 className="font-display text-xl font-semibold">Classificação</h2>
              <div className="grid gap-4 lg:grid-cols-2">
                {tables.map((t) => {
                  const division = season?.divisions.find((d) => d.id === t.divisionId);
                  return (
                    <StandingsTable
                      key={`${t.divisionId}-${t.group ?? ''}`}
                      title={`${division?.name ?? 'Divisão'}${t.group ? ` · Grupo ${t.group}` : ''}`}
                      rows={t.rows}
                      personOf={personOf}
                      limit={4}
                      compact
                      qualifiers={
                        division?.format === 'GroupsThenKnockout' && t.group ? division.qualifiersPerGroup : 0
                      }
                    />
                  );
                })}
              </div>
            </section>
          ) : null}
          <div className="grid gap-4 lg:grid-cols-2">
            <Games title="Últimos resultados" ids={current.recentMatchIds} byId={byId} personOf={personOf} />
            <Games title="Próximos jogos" ids={current.upcomingMatchIds} byId={byId} personOf={personOf} />
          </div>
        </>
      ) : null}
    </div>
  );
}

function ChampionBanner({
  champion,
  personOf,
}: {
  champion: NonNullable<PublicDashboard['lastChampion']>;
  personOf: PersonOf;
}) {
  const person = personOf(champion.championId);
  const crest = imageUrl(champion.crestPath);
  return (
    <section
      className="relative overflow-hidden rounded-[var(--radius-card)] border border-gold-600 bg-[radial-gradient(ellipse_at_top_left,var(--color-gold-700),var(--color-charcoal-950)_70%)] p-5 sm:p-8"
      data-testid="champion-banner"
    >
      <p className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.3em] text-gold-300">
        <Crown aria-hidden="true" className="size-4" /> Último campeão
      </p>
      <div className="mt-4 flex flex-col items-center gap-5 text-center sm:flex-row sm:text-left">
        <div className="relative shrink-0">
          <Avatar
            name={person.name}
            src={person.photoUrl}
            className="size-28 border-2 border-gold-500 text-2xl"
          />
          {crest ? (
            <img
              src={crest}
              alt={champion.club ? `Escudo do ${champion.club}` : 'Escudo'}
              className="absolute -bottom-2 -right-2 size-12 rounded-full bg-charcoal-900 object-contain p-1"
            />
          ) : null}
        </div>
        <div className="min-w-0">
          <h2 className="font-display text-3xl font-bold" data-testid="champion-name">
            {person.name}
          </h2>
          <p className="text-sm text-charcoal-200">
            {champion.club ? `${champion.club} · ` : ''}
            {champion.season} · {champion.division}
          </p>
          <p className="text-xs text-charcoal-400">{champion.gameVersion}</p>
          {champion.final.length > 0 ? (
            <div className="mt-3 flex flex-col gap-1" data-testid="champion-final">
              {champion.final.map((leg, i) => (
                <p key={i} className="font-display text-lg">
                  {personOf(leg.homeId).name}{' '}
                  <span className="text-gold-300">
                    {leg.homeGoals} x {leg.awayGoals}
                  </span>{' '}
                  {personOf(leg.awayId).name}
                  {leg.shootoutWinnerId ? (
                    <span className="ml-2 text-xs text-charcoal-300">
                      (pênaltis: {personOf(leg.shootoutWinnerId).name})
                    </span>
                  ) : null}
                </p>
              ))}
            </div>
          ) : champion.runnerUpId ? (
            <p className="mt-3 text-sm text-charcoal-300">Vice: {personOf(champion.runnerUpId).name}</p>
          ) : null}
        </div>
      </div>
    </section>
  );
}

function Games({
  title,
  ids,
  byId,
  personOf,
}: {
  title: string;
  ids: string[];
  byId: Map<string, PublicMatch>;
  personOf: PersonOf;
}) {
  return (
    <Card className="flex flex-col gap-2">
      <h2 className="text-sm font-semibold uppercase tracking-wider text-charcoal-300">{title}</h2>
      {ids.length === 0 ? (
        <p className="text-sm text-charcoal-400">Nenhum por enquanto.</p>
      ) : (
        <ul className="flex flex-col divide-y divide-charcoal-800 text-sm">
          {ids.map((id) => {
            const m = byId.get(id);
            if (!m) return null;
            return (
              <li
                key={id}
                className="grid grid-cols-[1fr_auto_1fr] items-center gap-2 py-2"
                data-testid="home-game"
              >
                <PlayerChip
                  person={personOf(m.homeId)}
                  size="sm"
                  className="flex-row-reverse justify-self-end text-right"
                />
                <span className="font-display font-bold text-gold-300">
                  {m.state === 'Scheduled'
                    ? m.deadline
                      ? `até ${dateOnly(m.deadline)}`
                      : `rodada ${String(m.round)}`
                    : formatScore(m)}
                </span>
                <PlayerChip person={personOf(m.awayId)} size="sm" />
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
