import { cn } from './cn';
import { initials, safeColor } from './crest-utils';

export interface ClubCrestProps {
  name: string;
  shortName?: string | null | undefined;
  primaryColor?: string | null | undefined;
  secondaryColor?: string | null | undefined;
  src?: string | null | undefined;
  className?: string;
}

/** Uploaded crest, or a generated monogram in the club colors when there is none (PRD §5). */
export function ClubCrest({ name, shortName, primaryColor, secondaryColor, src, className }: ClubCrestProps) {
  if (src) {
    return <img src={src} alt={`Escudo do ${name}`} className={cn('size-10 object-contain', className)} />;
  }

  const fill = safeColor(primaryColor, '#323743');
  const ink = safeColor(secondaryColor, '#F5F3EE');
  return (
    <svg
      viewBox="0 0 40 44"
      className={cn('size-10', className)}
      role="img"
      aria-label={`Monograma do ${name}`}
    >
      <path
        d="M20 1 L38 6 V21 C38 32 30 39 20 43 C10 39 2 32 2 21 V6 Z"
        fill={fill}
        stroke={ink}
        strokeWidth="1.5"
      />
      <text
        x="20"
        y="25"
        textAnchor="middle"
        fontSize="11"
        fontWeight="700"
        fontFamily="system-ui, sans-serif"
        fill={ink}
      >
        {initials(shortName ?? name)}
      </text>
    </svg>
  );
}

export interface AvatarProps {
  name: string;
  src?: string | null | undefined;
  className?: string;
}

export function Avatar({ name, src, className }: AvatarProps) {
  if (src) {
    return (
      <img src={src} alt={`Foto de ${name}`} className={cn('size-12 rounded-full object-cover', className)} />
    );
  }

  return (
    <span
      aria-hidden="true"
      className={cn(
        'flex size-12 items-center justify-center rounded-full border border-gold-700 bg-charcoal-800 font-display text-sm font-bold text-gold-300',
        className,
      )}
    >
      {initials(name, 2)}
    </span>
  );
}
