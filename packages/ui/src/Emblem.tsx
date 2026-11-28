import { cn } from './cn';

export interface EmblemProps {
  className?: string;
  /** Accessible label. Pass an empty string when the emblem is decorative next to the brand name. */
  title?: string;
  variant?: 'color' | 'mono';
}

/**
 * Provisional original emblem: a heraldic shield with a stylised owl (vision, intelligence),
 * swept wings and a football at its base. Not based on any existing crest or logo.
 */
export function Emblem({ className, title = 'Griffy Champions League', variant = 'color' }: EmblemProps) {
  const gold = variant === 'mono' ? 'currentColor' : 'var(--color-gold-500)';
  const light = variant === 'mono' ? 'currentColor' : 'var(--color-gold-300)';
  const field = variant === 'mono' ? 'none' : 'var(--color-charcoal-850)';
  const decorative = title === '';

  return (
    <svg
      viewBox="0 0 64 72"
      className={cn('h-10 w-auto', className)}
      role={decorative ? undefined : 'img'}
      aria-hidden={decorative ? true : undefined}
      aria-label={decorative ? undefined : title}
    >
      {/* Shield */}
      <path
        d="M32 2 L60 10 V34 C60 52 47 64 32 70 C17 64 4 52 4 34 V10 Z"
        fill={field}
        stroke={gold}
        strokeWidth="2.5"
        strokeLinejoin="round"
      />
      <path
        d="M32 7 L55 13.5 V34 C55 49 44.5 59 32 64.5"
        fill="none"
        stroke={gold}
        strokeOpacity="0.35"
        strokeWidth="1"
      />
      {/* Wings */}
      <path
        d="M12 30 C16 22 22 20 26 22 C22 26 20 32 21 40 C17 38 13 35 12 30 Z"
        fill={gold}
        fillOpacity="0.85"
      />
      <path
        d="M52 30 C48 22 42 20 38 22 C42 26 44 32 43 40 C47 38 51 35 52 30 Z"
        fill={gold}
        fillOpacity="0.85"
      />
      {/* Owl head with ear tufts */}
      <path
        d="M22 18 L26 24 C28 22.5 30 22 32 22 C34 22 36 22.5 38 24 L42 18 L41 28 C41 35 37 40 32 40 C27 40 23 35 23 28 Z"
        fill={field}
        stroke={light}
        strokeWidth="1.8"
        strokeLinejoin="round"
      />
      {/* Eyes */}
      <circle cx="28" cy="29" r="3.6" fill="none" stroke={light} strokeWidth="1.6" />
      <circle cx="36" cy="29" r="3.6" fill="none" stroke={light} strokeWidth="1.6" />
      <circle cx="28" cy="29" r="1.3" fill={light} />
      <circle cx="36" cy="29" r="1.3" fill={light} />
      {/* Beak */}
      <path d="M30.5 33 L32 36.5 L33.5 33 Z" fill={gold} />
      {/* Football */}
      <circle cx="32" cy="52" r="6.5" fill="none" stroke={gold} strokeWidth="1.8" />
      <path d="M32 48.6 L35.1 50.9 L33.9 54.5 H30.1 L28.9 50.9 Z" fill={gold} />
    </svg>
  );
}
