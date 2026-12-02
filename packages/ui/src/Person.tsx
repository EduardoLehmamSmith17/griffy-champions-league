import { cn } from './cn';
import { Avatar } from './Crest';
import type { Person } from './person-utils';

/**
 * Player photo with the club crest on the corner, plus name (and club, when `withClub`). Missing photo shows the
 * initials; missing crest is simply omitted (never a broken image). Long names and clubs end with "…" and show the
 * full text on hover: the chip never grows past its container (no overlap on phones).
 */
export function PlayerChip({
  person,
  size = 'md',
  withClub = false,
  className,
}: {
  person: Person;
  size?: 'sm' | 'md' | 'lg';
  withClub?: boolean;
  className?: string;
}) {
  const avatar = size === 'lg' ? 'size-16' : size === 'sm' ? 'size-7 text-[10px]' : 'size-9 text-xs';
  const crest = size === 'lg' ? 'size-8' : size === 'sm' ? 'size-4' : 'size-5';
  return (
    <span className={cn('inline-flex min-w-0 max-w-full items-center gap-2', className)}>
      <span className="relative shrink-0">
        <Avatar name={person.name} src={person.photoUrl} className={avatar} />
        {person.crestUrl ? (
          <img
            src={person.crestUrl}
            alt={person.club ? `Escudo do ${person.club}` : 'Escudo'}
            className={cn(
              'absolute -bottom-1 -right-1 rounded-full bg-charcoal-900 object-contain p-0.5',
              crest,
            )}
          />
        ) : null}
      </span>
      <span className="flex min-w-0 flex-col leading-tight">
        <span className="truncate font-medium" title={person.name}>
          {person.name}
        </span>
        {withClub && person.club ? (
          <span className="truncate text-xs text-charcoal-400" title={person.club}>
            {person.club}
          </span>
        ) : null}
      </span>
    </span>
  );
}
