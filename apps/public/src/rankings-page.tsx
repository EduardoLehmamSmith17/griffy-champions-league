import { useState, type ReactNode } from 'react';
import { Link } from '@tanstack/react-router';
import {
  GRIFFY_RATING,
  formatScore,
  modalityLabels,
  type Modality,
  type PublicCategoryStats,
  type PublicMatch,
  type PublicRating,
} from '@griffy/contracts';
import { Button, Card, EmptyState, Field, PageHeader, Select } from '@griffy/ui';
import { useEvents, useHallOfFame, useMatches, useNames, useSeasons, useStats } from './data';
import type { PublicPage } from './navigation';
import {
  blockOf,
  formatValue,
  isNormalized,
  levelLabels,
  matchesBehind,
  metricLabels,
  rankPlayers,
  rankRatings,
  scopeSeasons,
  type Level,
  type Metric,
  type RankingRow,
} from './rankings-utils';

const MAX_ROWS = 50;

function ProfileLink({ id, modality, name }: { id: string; modality: Modality; name: string }) {
  return modality === 'Clubs' ? (
    <Link to="/times/$teamId" params={{ teamId: id }} className="font-medium hover:text-gold-300">
      {name}
    </Link>
  ) : (
    <Link
      to="/jogadores/$participantId"
      params={{ participantId: id }}
      className="font-medium hover:text-gold-300"
    >
      {name}
    </Link>
  );
}

function MatchLinks({
  matches,
  nameOf,
}: {
  matches: readonly PublicMatch[];
  nameOf: (id: string) => string;
}) {
  if (matches.length === 0) return <p className="text-sm text-charcoal-400">Nenhuma partida oficial.</p>;
  return (
    <ul className="flex flex-col gap-1 text-sm">
      {matches.map((m) => (
        <li key={m.id}>
          <Link to="/partidas/$matchId" params={{ matchId: m.id }} className="hover:text-gold-300">
            {nameOf(m.homeId)} {formatScore(m)} {nameOf(m.awayId)}
          </Link>
        </li>
      ))}
    </ul>
  );
}

function RatingHistory({ rating, nameOf }: { rating: PublicRating; nameOf: (id: string) => string }) {
  return (
    <ol className="flex flex-col gap-1 text-sm">
      {[...rating.history].reverse().map((h) => {
        const delta = h.after - h.before;
        return (
          <li key={h.matchId}>
            <Link to="/partidas/$matchId" params={{ matchId: h.matchId }} className="hover:text-gold-300">
              x {nameOf(h.opponentId)}: {h.before} → {h.after} ({delta >= 0 ? '+' : ''}
              {delta})
            </Link>
          </li>
        );
      })}
    </ol>
  );
}

function Row({
  row,
  metric,
  modality,
  nameOf,
  details,
}: {
  row: RankingRow;
  metric: Metric;
  modality: Modality;
  nameOf: (id: string) => string;
  details: () => ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const name = nameOf(row.participantId);
  return (
    <li className="flex flex-col gap-2 py-2" data-testid="ranking-row">
      <div className="flex flex-wrap items-center gap-3">
        <span className="w-8 text-charcoal-400">{row.position}º</span>
        <span className="min-w-0 flex-1">
          <ProfileLink id={row.participantId} modality={modality} name={name} />
        </span>
        <span className="font-display text-lg font-semibold" data-testid="ranking-value">
          {formatValue(metric, row.value)}
        </span>
        <span className="w-20 text-right text-xs text-charcoal-400">{row.played} jogos</span>
        <Button
          type="button"
          variant="ghost"
          aria-expanded={open}
          aria-label={`${open ? 'Esconder' : 'Ver'} as partidas de ${name}`}
          onClick={() => setOpen((x) => !x)}
        >
          {open ? 'Esconder' : 'Partidas'}
        </Button>
      </div>
      {open ? <div className="pl-11">{details()}</div> : null}
    </li>
  );
}

function RatingFormula() {
  return (
    <Card className="flex flex-col gap-2 text-sm text-charcoal-300" data-testid="rating-formula">
      <h2 className="font-display text-lg font-semibold text-charcoal-50">
        Como o Griffy Rating é calculado
      </h2>
      <p>
        Elo clássico, separado por categoria. Todo mundo começa com {GRIFFY_RATING.initial}. Depois de cada
        partida: novo = antigo + {GRIFFY_RATING.k} × (resultado − esperado). Resultado: vitória 1, empate 0,5,
        derrota 0. Esperado = 1 ÷ (1 + 10^((rating do adversário − o seu) ÷ 400)).
      </p>
      <p>
        Ganhar de quem tem rating maior vale mais. O placar não muda o ganho. Decisão por pênaltis conta como
        empate e derrota dupla como derrota para os dois. WO e amistosos contam; partidas anuladas não. No Pro
        Clubs o rating é do time. Toque em &quot;Partidas&quot; para ver cada jogo que mexeu no número.
      </p>
    </Card>
  );
}

/** E6 (D26): rankings by level (carreira, versão, evento, competição), category and metric, with the matches behind. */
export function RankingsPage({ page }: { page: PublicPage }) {
  const stats = useStats();
  const seasons = useSeasons();
  const events = useEvents();
  const matches = useMatches();
  const hall = useHallOfFame();
  const nameOf = useNames();
  // An event page links here with ?evento=<id>&categoria=<modality>: open that event's ranking. Unknown values
  // simply match nothing and fall back to the defaults below.
  const [initial] = useState(() => new URLSearchParams(window.location.search));
  const fromEvent = initial.get('evento');
  const [modality, setModality] = useState<Modality | ''>(
    (Object.keys(modalityLabels) as Modality[]).find((m) => m === initial.get('categoria')) ?? '',
  );
  const [level, setLevel] = useState<Level>(fromEvent ? 'event' : 'career');
  const [key, setKey] = useState(fromEvent ?? '');
  const [metric, setMetric] = useState<Metric>(fromEvent ? 'points' : 'griffyRating');

  const categories = stats.data?.categories ?? [];
  if (stats.isPending) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <p className="text-sm text-charcoal-300" role="status">
          Carregando rankings…
        </p>
      </>
    );
  }
  if (!stats.data || categories.length === 0) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <EmptyState
          icon={page.icon}
          title={stats.isError ? 'Não foi possível carregar os rankings' : page.emptyTitle}
          description="Os rankings aparecem aqui com os resultados oficiais."
        />
      </>
    );
  }

  const category: PublicCategoryStats =
    categories.find((c) => c.modality === modality) ?? (categories[0] as PublicCategoryStats);
  const allSeasons = seasons.data?.seasons ?? [];
  const allEvents = events.data?.events ?? [];
  const minimum = hall.data?.rankingMinimumMatches ?? 0;

  const keys: { id: string; label: string }[] =
    level === 'version'
      ? category.versions.map((v) => ({ id: v.gameVersion, label: v.gameVersion }))
      : level === 'event'
        ? category.events.map((e) => ({
            id: e.eventId,
            label: allEvents.find((x) => x.id === e.eventId)?.name ?? 'Evento',
          }))
        : level === 'competition'
          ? allSeasons
              .filter(
                (s) =>
                  (s.modality ?? 'RealClubs') === category.modality &&
                  stats.data.seasons.some((b) => b.seasonId === s.id && b.players.length > 0),
              )
              .map((s) => ({ id: s.id, label: `${s.name} · ${s.edition}` }))
          : [];
  const scopeKey = level === 'career' ? null : (keys.find((k) => k.id === key)?.id ?? keys[0]?.id ?? null);
  const scope = { level, key: scopeKey };
  const seasonIds = new Set(scopeSeasons(allSeasons, allEvents, category.modality, scope).map((s) => s.id));

  const block = blockOf(stats.data, category, scope);
  const rows =
    metric === 'griffyRating'
      ? rankRatings(category.ratings, minimum)
      : block
        ? rankPlayers(block, metric, minimum)
        : [];
  const allMatches = matches.data?.matches ?? [];

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <Card className="mb-6 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Field label="Categoria" htmlFor="rk-category">
          <Select
            id="rk-category"
            value={category.modality}
            onChange={(e) => setModality(e.target.value as Modality)}
          >
            {categories.map((c) => (
              <option key={c.modality} value={c.modality}>
                {modalityLabels[c.modality]}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Métrica" htmlFor="rk-metric">
          <Select id="rk-metric" value={metric} onChange={(e) => setMetric(e.target.value as Metric)}>
            {(Object.keys(metricLabels) as Metric[]).map((m) => (
              <option key={m} value={m}>
                {metricLabels[m]}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Nível" htmlFor="rk-level">
          <Select
            id="rk-level"
            value={level}
            disabled={metric === 'griffyRating'}
            onChange={(e) => {
              setLevel(e.target.value as Level);
              setKey('');
            }}
          >
            {(Object.keys(levelLabels) as Level[]).map((l) => (
              <option key={l} value={l}>
                {levelLabels[l]}
              </option>
            ))}
          </Select>
        </Field>
        {level !== 'career' && metric !== 'griffyRating' ? (
          <Field label={levelLabels[level]} htmlFor="rk-key">
            <Select id="rk-key" value={scopeKey ?? ''} onChange={(e) => setKey(e.target.value)}>
              {keys.map((k) => (
                <option key={k.id} value={k.id}>
                  {k.label}
                </option>
              ))}
            </Select>
          </Field>
        ) : null}
      </Card>
      <p className="mb-4 text-sm text-charcoal-300" data-testid="ranking-rules">
        {metric === 'griffyRating'
          ? `Griffy Rating da carreira em ${modalityLabels[category.modality]}. `
          : `${levelLabels[level]} · só ${modalityLabels[category.modality]}, sem amistosos. `}
        {isNormalized(metric)
          ? `Ranking normalizado: só entra quem tem pelo menos ${Math.max(1, minimum)} partidas.`
          : 'Números absolutos: todos entram.'}
      </p>
      {rows.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title="Ninguém neste ranking ainda"
          description="Ainda não há partidas oficiais suficientes com estes filtros."
        />
      ) : (
        <Card>
          <ol
            className="flex flex-col divide-y divide-charcoal-800"
            aria-label={`Ranking: ${metricLabels[metric]}`}
          >
            {rows.slice(0, MAX_ROWS).map((row) => (
              <Row
                key={row.participantId}
                row={row}
                metric={metric}
                modality={category.modality}
                nameOf={nameOf}
                details={() => {
                  if (metric === 'griffyRating') {
                    const rating = category.ratings.find((r) => r.participantId === row.participantId);
                    return rating ? <RatingHistory rating={rating} nameOf={nameOf} /> : null;
                  }
                  return (
                    <MatchLinks
                      matches={matchesBehind(allMatches, seasonIds, row.participantId)}
                      nameOf={nameOf}
                    />
                  );
                }}
              />
            ))}
          </ol>
        </Card>
      )}
      {metric === 'griffyRating' ? (
        <div className="mt-6">
          <RatingFormula />
        </div>
      ) : null}
    </>
  );
}
