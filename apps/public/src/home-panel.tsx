import { formatScore, type PublicMatch } from '@griffy/contracts';
import { Card, HighlightsGrid, StatTile } from '@griffy/ui';
import { useDashboard, useMatches, useNames, useStats } from './data';

const dateOnly = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('pt-BR');

/**
 * Home panel (PRD §9) from dashboard.json + stats.json + matches.json. Only displays published numbers; with no
 * current championship it shows nothing instead of inventing data. Champion banner arrives with PROMPT 07.
 */
export function HomePanel() {
  const dashboard = useDashboard();
  const stats = useStats();
  const matches = useMatches();
  const nameOf = useNames();

  if (!dashboard.data) return null;
  const { currentSeason: current, announcements } = dashboard.data;
  const block = stats.data?.seasons.find((s) => s.seasonId === current?.seasonId);
  const byId = new Map((matches.data?.matches ?? []).map((m) => [m.id, m]));

  return (
    <div className="mt-6 flex flex-col gap-6">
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
            <HighlightsGrid highlights={block.highlights} nameOf={nameOf} />
          ) : null}
          <div className="grid gap-4 lg:grid-cols-2">
            <Games title="Últimos resultados" ids={current.recentMatchIds} byId={byId} nameOf={nameOf} />
            <Games title="Próximos jogos" ids={current.upcomingMatchIds} byId={byId} nameOf={nameOf} />
          </div>
        </>
      ) : null}
    </div>
  );
}

function Games({
  title,
  ids,
  byId,
  nameOf,
}: {
  title: string;
  ids: string[];
  byId: Map<string, PublicMatch>;
  nameOf: (id: string) => string;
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
              <li key={id} className="flex items-center justify-between gap-3 py-2" data-testid="home-game">
                <span>
                  {nameOf(m.homeId)} <span className="text-charcoal-400">x</span> {nameOf(m.awayId)}
                </span>
                <span className="font-display font-bold text-gold-300">
                  {m.state === 'Scheduled'
                    ? m.deadline
                      ? `até ${dateOnly(m.deadline)}`
                      : `rodada ${String(m.round)}`
                    : formatScore(m)}
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
