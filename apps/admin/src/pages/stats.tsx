import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { EmptyState, Field, HighlightsGrid, PageHeader, PlayerStatsTable, Select, Tabs } from '@griffy/ui';
import { apiFetch } from '../api';
import { ErrorMessage, Loading } from '../components';
import type { AdminPage } from '../navigation';
import { toPersonOf } from '../people';
import type { AdminStats } from '../types';

type View = 'season' | 'career' | 'versions';

/** Statistics (PROMPT 06): numbers calculated by the API; this page only displays them. */
export function StatsPage({ page }: { page: AdminPage }) {
  const stats = useQuery({ queryKey: ['stats'], queryFn: () => apiFetch<AdminStats>('/api/stats') });
  const [view, setView] = useState<View>('season');
  const [seasonId, setSeasonId] = useState('');

  if (stats.isPending) return <Loading what="estatísticas" />;
  if (stats.isError) return <ErrorMessage error={stats.error} />;

  const { stats: data, seasons } = stats.data;
  const personOf = toPersonOf(stats.data.people);
  const withStats = seasons.filter((s) => data.seasons.some((b) => b.seasonId === s.id));
  const selected = seasonId || withStats[0]?.id || '';
  const seasonBlock = data.seasons.find((b) => b.seasonId === selected);

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <Tabs
        label="Recorte"
        active={view}
        onChange={setView}
        tabs={[
          { id: 'season', label: 'Temporada' },
          { id: 'career', label: 'Carreira' },
          { id: 'versions', label: 'Por versão' },
        ]}
      />
      {view === 'season' ? (
        withStats.length === 0 ? (
          <EmptyState
            icon={page.icon}
            title={page.emptyTitle}
            description="Os números aparecem com os resultados."
          />
        ) : (
          <div className="flex flex-col gap-4">
            <Field label="Campeonato" htmlFor="stats-season" className="max-w-md">
              <Select id="stats-season" value={selected} onChange={(e) => setSeasonId(e.target.value)}>
                {withStats.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name}
                    {s.isDemo ? ' (demonstração)' : ''}
                  </option>
                ))}
              </Select>
            </Field>
            {seasonBlock ? (
              <>
                <HighlightsGrid highlights={seasonBlock.highlights} personOf={personOf} />
                <PlayerStatsTable
                  players={seasonBlock.players}
                  personOf={personOf}
                  caption="Jogadores da temporada"
                />
              </>
            ) : null}
          </div>
        )
      ) : null}
      {view === 'career' ? (
        <div className="flex flex-col gap-4">
          <p className="text-sm text-charcoal-300">
            Todas as partidas oficiais de todos os campeonatos (demonstração fica de fora).
          </p>
          <HighlightsGrid highlights={data.career.highlights} personOf={personOf} />
          <PlayerStatsTable players={data.career.players} personOf={personOf} caption="Carreira" />
        </div>
      ) : null}
      {view === 'versions' ? (
        data.versions.length === 0 ? (
          <EmptyState icon={page.icon} title={page.emptyTitle} />
        ) : (
          <div className="flex flex-col gap-8">
            {data.versions.map((v) => (
              <section key={v.gameVersion} className="flex flex-col gap-3">
                <h2 className="font-display text-xl font-semibold">{v.gameVersion}</h2>
                <PlayerStatsTable players={v.players} personOf={personOf} caption={v.gameVersion} />
              </section>
            ))}
          </div>
        )
      ) : null}
    </>
  );
}
