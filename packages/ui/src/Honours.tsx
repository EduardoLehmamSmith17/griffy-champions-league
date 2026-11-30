import { useState } from 'react';
import { Crown, Medal, Swords } from 'lucide-react';
import {
  competitionCategoryLabels,
  rankingInfo,
  rivalryLabel,
  type PublicPodium,
  type PublicRanking,
  type PublicRivalry,
} from '@griffy/contracts';
import { Badge, Card } from './Card';
import { cn } from './cn';
import { Hint } from './Hint';
import { PlayerChip } from './Person';
import type { PersonOf } from './person-utils';

/**
 * Hall of Fame and rivalry display shared by the admin and the public site. Only shows what the API calculated
 * (hall-of-fame.json / rivalries.json); every total can be expanded to the championships that compose it.
 */
const stars = (n: number) => '★'.repeat(n);

function formatValue(ranking: PublicRanking, value: number) {
  return ranking.key === 'percentage' ? `${value.toLocaleString('pt-BR')}%` : value.toLocaleString('pt-BR');
}

export function RankingCard({
  ranking,
  personOf,
  limit = 10,
}: {
  ranking: PublicRanking;
  personOf: PersonOf;
  limit?: number;
}) {
  const info = rankingInfo[ranking.key];
  const [open, setOpen] = useState<string | null>(null);
  return (
    <Card className="flex flex-col gap-3" data-testid={`ranking-${ranking.key}`}>
      <h3 className="font-display text-lg font-semibold">
        <Hint label={info.title}>{info.hint}</Hint>
      </h3>
      {ranking.entries.length === 0 ? (
        <p className="text-sm text-charcoal-400">Ainda sem dados.</p>
      ) : (
        <ol className="flex flex-col divide-y divide-charcoal-800 text-sm">
          {ranking.entries.slice(0, limit).map((e) => (
            <li key={e.participantId} className="py-2">
              <button
                type="button"
                className="flex w-full items-center gap-3 text-left"
                aria-expanded={open === e.participantId}
                onClick={() => setOpen(open === e.participantId ? null : e.participantId)}
              >
                <span
                  className={cn(
                    'flex size-7 shrink-0 items-center justify-center rounded-full text-xs font-bold',
                    e.position === 1 ? 'bg-gold-500 text-charcoal-950' : 'bg-charcoal-800 text-charcoal-200',
                  )}
                >
                  {e.position}
                </span>
                <PlayerChip person={personOf(e.participantId)} size="sm" className="flex-1" />
                <span className="font-display font-bold text-gold-300">
                  {formatValue(ranking, e.value)}
                  <span className="ml-1 text-xs font-normal text-charcoal-400">
                    {e.value === 1 ? info.unit[0] : info.unit[1]}
                  </span>
                </span>
              </button>
              {open === e.participantId ? (
                <ul
                  className="mt-2 flex flex-col gap-1 pl-10 text-xs text-charcoal-300"
                  aria-label="Composição"
                >
                  {e.composition.map((c, i) => (
                    <li key={`${c.label}-${String(i)}`} className="flex justify-between gap-3">
                      <span className="truncate">{c.label}</span>
                      <span className="shrink-0 text-ivory">{c.value}</span>
                    </li>
                  ))}
                </ul>
              ) : null}
            </li>
          ))}
        </ol>
      )}
    </Card>
  );
}

export function PodiumCard({ podium, personOf }: { podium: PublicPodium; personOf: PersonOf }) {
  const nameOf = (id: string) => personOf(id).name;
  return (
    <Card className="flex flex-col gap-2" data-testid="podium">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="font-display font-semibold">
          {podium.season} · {podium.division}
        </p>
        <span className="flex gap-1">
          <Badge title="Peso do título">{stars(podium.weight)}</Badge>
          {podium.category !== 'Main' ? <Badge>{competitionCategoryLabels[podium.category]}</Badge> : null}
          {podium.source === 'Historical' ? (
            <Badge className="border-charcoal-600 text-charcoal-300">Histórico</Badge>
          ) : null}
        </span>
      </div>
      <p className="text-xs text-charcoal-400">{podium.gameVersion}</p>
      <ol className="flex flex-col gap-1 text-sm">
        <li className="flex items-center gap-2 font-semibold text-gold-300">
          <Crown aria-hidden="true" className="size-4" />{' '}
          <PlayerChip person={personOf(podium.championId)} withClub />
        </li>
        {podium.runnerUpId ? (
          <li className="flex items-center gap-2">
            <Medal aria-hidden="true" className="size-4 text-charcoal-300" /> Vice:{' '}
            {nameOf(podium.runnerUpId)}
          </li>
        ) : null}
        {podium.thirdId ? (
          <li className="flex items-center gap-2">
            <Medal aria-hidden="true" className="size-4 text-charcoal-400" /> 3º: {nameOf(podium.thirdId)}
          </li>
        ) : null}
      </ol>
      {podium.publicReason ? (
        <p className="text-xs text-charcoal-300">Motivo: {podium.publicReason}</p>
      ) : null}
    </Card>
  );
}

const score = (s: { a: number; b: number }) => `${String(s.a)} x ${String(s.b)}`;

export function RivalryCard({ rivalry: r, personOf }: { rivalry: PublicRivalry; personOf: PersonOf }) {
  const nameOf = (id: string) => personOf(id).name;
  const label = rivalryLabel(r, nameOf);
  return (
    <Card className="flex flex-col gap-3" data-testid="rivalry">
      <div className="flex flex-wrap items-center gap-2">
        <Swords aria-hidden="true" className="size-4 text-gold-400" />
        <p className="flex min-w-0 flex-1 flex-wrap items-center gap-2 font-display font-semibold">
          <PlayerChip person={personOf(r.playerA)} withClub /> <span className="text-charcoal-400">x</span>{' '}
          <PlayerChip person={personOf(r.playerB)} withClub />
        </p>
        {label ? <Badge data-testid="rivalry-label">{label}</Badge> : null}
      </div>
      <div className="grid grid-cols-3 gap-2 text-center">
        <div>
          <p className="font-display text-2xl font-bold text-gold-300">{r.winsA}</p>
          <p className="truncate text-xs text-charcoal-400">vitórias {nameOf(r.playerA)}</p>
        </div>
        <div>
          <p className="font-display text-2xl font-bold">{r.draws}</p>
          <p className="text-xs text-charcoal-400">empates</p>
        </div>
        <div>
          <p className="font-display text-2xl font-bold text-gold-300">{r.winsB}</p>
          <p className="truncate text-xs text-charcoal-400">vitórias {nameOf(r.playerB)}</p>
        </div>
      </div>
      <dl className="grid gap-x-4 gap-y-1 text-xs text-charcoal-300 sm:grid-cols-2">
        <div className="flex justify-between gap-2">
          <dt>Jogos</dt>
          <dd className="text-ivory">{r.matches}</dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt>Gols</dt>
          <dd className="text-ivory">{score({ a: r.goalsA, b: r.goalsB })}</dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt>Últimos</dt>
          <dd className="text-ivory">{r.recent.map(score).join(' · ') || '–'}</dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt>Placares mais comuns</dt>
          <dd className="text-ivory">
            {r.frequentScores.map((f) => `${score(f)} (${String(f.count)})`).join(' · ') || '–'}
          </dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt>Maior goleada de {nameOf(r.playerA)}</dt>
          <dd className="text-ivory">{r.biggestWinA ? score(r.biggestWinA) : '–'}</dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt>Maior goleada de {nameOf(r.playerB)}</dt>
          <dd className="text-ivory">{r.biggestWinB ? score(r.biggestWinB) : '–'}</dd>
        </div>
      </dl>
      <p className="text-xs text-charcoal-400">
        {r.seasons.join(' · ')} — {r.gameVersions.join(', ')}
      </p>
    </Card>
  );
}

/** Explains the label rules with the configured numbers (transparency of every label). */
export function RivalryRules({
  minimumMatches,
  dominancePercent,
}: {
  minimumMatches: number;
  dominancePercent: number;
}) {
  return (
    <p className="text-sm text-charcoal-300">
      Rótulos só a partir de {minimumMatches} confrontos. Equilibrada: diferença de no máximo 1 vitória.
      Freguesia (carrasco x freguês): um lado tem pelo menos {dominancePercent}% das vitórias do confronto.
    </p>
  );
}
