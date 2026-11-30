import type { PublicBracketTie } from '@griffy/contracts';
import { Card } from './Card';
import { cn } from './cn';
import { PlayerChip } from './Person';
import { unknownPerson, type PersonOf } from './person-utils';

/**
 * Knockout tree (requested on 30/11/2026): one column per round, revealed round by round with a short animation.
 * Sides, aggregate and winner come from the API (seasons.json "bracket"); nothing is calculated here.
 */
const delays = [
  '',
  '[animation-delay:150ms]',
  '[animation-delay:300ms]',
  '[animation-delay:450ms]',
  '[animation-delay:600ms]',
  '[animation-delay:750ms]',
];

function Side({
  id,
  goals,
  winner,
  personOf,
}: {
  id: string | null;
  goals: number | null;
  winner: boolean;
  personOf: PersonOf;
}) {
  return (
    <div
      className={cn(
        'flex items-center justify-between gap-2 rounded-md px-2 py-1',
        winner && 'bg-gold-500/15',
      )}
    >
      {id ? (
        <PlayerChip person={personOf(id)} size="sm" className={cn(winner && 'text-gold-300')} />
      ) : (
        <PlayerChip
          person={{ ...unknownPerson, name: 'A definir' }}
          size="sm"
          className="text-charcoal-400"
        />
      )}
      <span className={cn('font-display font-bold', winner ? 'text-gold-300' : 'text-charcoal-300')}>
        {goals ?? '–'}
      </span>
    </div>
  );
}

function TieCard({ tie, personOf }: { tie: PublicBracketTie; personOf: PersonOf }) {
  return (
    <Card className="flex min-w-56 flex-col gap-1 p-2" data-testid="bracket-tie">
      <Side
        id={tie.homeId}
        goals={tie.homeGoals}
        winner={!!tie.winnerId && tie.winnerId === tie.homeId}
        personOf={personOf}
      />
      <Side
        id={tie.awayId}
        goals={tie.awayGoals}
        winner={!!tie.winnerId && tie.winnerId === tie.awayId}
        personOf={personOf}
      />
      <p className="px-2 text-[11px] text-charcoal-400">
        {tie.legs === 2 ? 'Ida e volta (agregado)' : 'Jogo único'}
        {tie.shootoutWinnerId ? ` · pênaltis: ${personOf(tie.shootoutWinnerId).name}` : ''}
      </p>
    </Card>
  );
}

export function BracketTree({ ties, personOf }: { ties: readonly PublicBracketTie[]; personOf: PersonOf }) {
  const third = ties.find((t) => t.id.endsWith('3P'));
  const rounds = [...new Set(ties.filter((t) => !t.id.endsWith('3P')).map((t) => t.roundOrder))].sort(
    (a, b) => a - b,
  );
  return (
    <div className="flex flex-col gap-4">
      <div className="flex gap-6 overflow-x-auto pb-2" aria-label="Chaveamento do mata-mata">
        {rounds.map((round, i) => {
          const list = ties.filter((t) => t.roundOrder === round && !t.id.endsWith('3P'));
          return (
            <section
              key={round}
              className={cn(
                'bracket-in flex shrink-0 flex-col justify-around gap-4',
                delays[Math.min(i, delays.length - 1)],
              )}
            >
              <h3 className="text-center text-xs font-semibold uppercase tracking-wider text-charcoal-300">
                {list[0]?.roundName}
              </h3>
              {list.map((t) => (
                <TieCard key={t.id} tie={t} personOf={personOf} />
              ))}
            </section>
          );
        })}
      </div>
      {third ? (
        <div className="bracket-in flex flex-col gap-2 [animation-delay:600ms]">
          <h3 className="text-xs font-semibold uppercase tracking-wider text-charcoal-300">
            {third.roundName}
          </h3>
          <TieCard tie={third} personOf={personOf} />
        </div>
      ) : null}
    </div>
  );
}
