import { useState } from 'react';
import { modalityLabels, type Modality } from '@griffy/contracts';
import {
  Card,
  EmptyState,
  PageHeader,
  PodiumCard,
  RankingCard,
  RivalryCard,
  RivalryRules,
  Tabs,
} from '@griffy/ui';
import { useHallOfFame, usePeople, useRivalries } from './data';
import type { PublicPage } from './navigation';

const dateFormatter = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeZone: 'America/Sao_Paulo' });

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

/** Hall of Fame (PRD §11): rankings across every game version, podiums and the public history of revoked titles. */
export function HallOfFamePage({ page }: { page: PublicPage }) {
  const hall = useHallOfFame();
  const [tab, setTab] = useState<'all' | Modality>('all');
  const personOf = usePeople();
  const nameOf = (id: string) => personOf(id).name;
  if (hall.isPending) return <Loading page={page} what="Hall da Fama" />;
  const data = hall.data;
  if (!data || (data.podiums.length === 0 && data.rankings.every((r) => r.entries.length === 0))) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <EmptyState
          icon={page.icon}
          title={hall.isError ? 'Não foi possível carregar o Hall da Fama' : page.emptyTitle}
          description="Os campeões aparecem aqui quando o organizador encerra um campeonato."
        />
      </>
    );
  }

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      {data.podiums.length > 0 ? (
        <section className="mb-8 flex flex-col gap-3">
          <h2 className="font-display text-xl font-semibold">Campeões</h2>
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
            {data.podiums.map((p) => (
              <PodiumCard key={`${p.season}-${p.division}`} podium={p} personOf={personOf} />
            ))}
          </div>
        </section>
      ) : null}
      <section className="flex flex-col gap-3">
        <h2 className="font-display text-xl font-semibold">Rankings históricos</h2>
        {data.byModality ? (
          <Tabs
            label="Modalidade dos rankings"
            active={tab}
            onChange={setTab}
            tabs={[
              { id: 'all', label: 'Geral' },
              ...data.byModality.map((m) => ({ id: m.modality, label: modalityLabels[m.modality] })),
            ]}
          />
        ) : null}
        <p className="text-sm text-charcoal-300">
          {tab === 'all' ? 'Somam todas as versões do jogo e todas as modalidades.' : 'Só esta modalidade.'}{' '}
          No Clubs, título e números contam para cada jogador do elenco que jogou pelo menos uma partida.
          Toque num jogador para ver os campeonatos que compõem o total. Melhor aproveitamento exige pelo
          menos {data.rankingMinimumMatches} partidas.
        </p>
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3" data-testid="rankings">
          {(tab === 'all'
            ? data.rankings
            : (data.byModality?.find((m) => m.modality === tab)?.rankings ?? [])
          ).map((r) => (
            <RankingCard key={r.key} ranking={r} personOf={personOf} />
          ))}
        </div>
      </section>
      {data.revoked.length > 0 ? (
        <Card className="mt-8 flex flex-col gap-2">
          <h2 className="font-display text-lg font-semibold">Títulos revogados</h2>
          <ul className="flex flex-col gap-1 text-sm text-charcoal-300">
            {data.revoked.map((r) => (
              <li key={`${r.season}-${r.division}-${String(r.position)}-${r.participantId}`}>
                {r.season} · {r.division} · {r.position}º {nameOf(r.participantId)} —{' '}
                {dateFormatter.format(new Date(r.revokedAt))}: {r.reason}
              </li>
            ))}
          </ul>
        </Card>
      ) : null}
    </>
  );
}

/** Rivalries (PRD §10): pairs that met most, labels with transparent criteria and the numbers behind them. */
export function RivalriesPage({ page }: { page: PublicPage }) {
  const rivalries = useRivalries();
  const personOf = usePeople();
  if (rivalries.isPending) return <Loading page={page} what="rivalidades" />;
  const data = rivalries.data;
  if (!data || data.rivalries.length === 0) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <EmptyState
          icon={page.icon}
          title={rivalries.isError ? 'Não foi possível carregar as rivalidades' : page.emptyTitle}
          description="Os confrontos aparecem aqui com os resultados oficiais."
        />
      </>
    );
  }

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <div className="mb-4">
        <RivalryRules minimumMatches={data.minimumMatches} dominancePercent={data.dominancePercent} />
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        {data.rivalries.slice(0, 30).map((r) => (
          <RivalryCard key={`${r.playerA}-${r.playerB}`} rivalry={r} personOf={personOf} />
        ))}
      </div>
    </>
  );
}
