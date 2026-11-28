import { useId } from 'react';
import { cn } from './cn';

export interface EmblemProps {
  className?: string;
  /** Accessible label. Pass an empty string when the emblem is decorative next to the brand name. */
  title?: string;
  /** color: gold on charcoal; mono: single color (currentColor), for light/dark backgrounds and print. */
  variant?: 'color' | 'mono';
  /** full: crest with ribbon; mark: compact icon (favicon, small sizes). */
  form?: 'full' | 'mark';
}

/**
 * Original Griffy emblem: a wizarding-school style heraldic shield (quartered field, sparkle stars,
 * ribbon) with a spread-wing owl perched on a football and a wand crossing behind the ball.
 * Inspired by fantasy heraldry only; it reuses no existing crest, house, symbol or lettering.
 */
export function Emblem({
  className,
  title = 'Griffy Champions League',
  variant = 'color',
  form = 'full',
}: EmblemProps) {
  const clipId = `griffy-shield-${useId().replace(/:/g, '')}`;
  const mono = variant === 'mono';
  const gold = mono ? 'currentColor' : 'var(--color-gold-500)';
  const light = mono ? 'currentColor' : 'var(--color-gold-300)';
  const field = mono ? 'none' : 'var(--color-charcoal-850)';
  const fieldAlt = mono ? 'none' : 'var(--color-charcoal-700)';
  const ink = mono ? 'var(--color-charcoal-950, #08090b)' : 'var(--color-charcoal-950)';
  const decorative = title === '';
  const a11y = decorative ? { 'aria-hidden': true as const } : { role: 'img' as const, 'aria-label': title };

  const shield = 'M60 4 L112 18 V64 C112 100 88 124 60 136 C32 124 8 100 8 64 V18 Z';
  const sparkle = (x: number, y: number, r: number) =>
    `M${x} ${y - r} L${x + r * 0.3} ${y - r * 0.3} L${x + r} ${y} L${x + r * 0.3} ${y + r * 0.3} L${x} ${y + r} L${x - r * 0.3} ${y + r * 0.3} L${x - r} ${y} L${x - r * 0.3} ${y - r * 0.3} Z`;

  if (form === 'mark') {
    return (
      <svg viewBox="0 0 120 140" className={cn('h-10 w-auto', className)} {...a11y}>
        <path d={shield} fill={field} stroke={gold} strokeWidth="6" strokeLinejoin="round" />
        <path d={sparkle(60, 26, 7)} fill={light} />
        <path
          d="M40 40 L48 52 C53 49 67 49 72 52 L80 40 L79 60 C79 74 71 84 60 84 C49 84 41 74 41 60 Z"
          fill={field}
          stroke={light}
          strokeWidth="5"
          strokeLinejoin="round"
        />
        <circle cx="52" cy="62" r="6" fill="none" stroke={light} strokeWidth="4" />
        <circle cx="68" cy="62" r="6" fill="none" stroke={light} strokeWidth="4" />
        <circle cx="60" cy="106" r="13" fill="none" stroke={gold} strokeWidth="5" />
        <path d="M60 99 L66 103.5 L63.7 110.5 H56.3 L54 103.5 Z" fill={gold} />
      </svg>
    );
  }

  return (
    <svg viewBox="0 0 120 156" className={cn('h-10 w-auto', className)} {...a11y}>
      <defs>
        <clipPath id={clipId}>
          <path d={shield} />
        </clipPath>
      </defs>

      {/* Quartered heraldic field */}
      <path d={shield} fill={field} />
      <g clipPath={`url(#${clipId})`}>
        <rect x="8" y="4" width="52" height="60" fill={fieldAlt} opacity="0.55" />
        <rect x="60" y="64" width="52" height="76" fill={fieldAlt} opacity="0.55" />
      </g>
      <path d={shield} fill="none" stroke={gold} strokeWidth="3" strokeLinejoin="round" />
      <path
        d={shield}
        fill="none"
        stroke={gold}
        strokeOpacity="0.45"
        strokeWidth="1"
        transform="translate(60 70) scale(0.9) translate(-60 -70)"
      />

      {/* Arc of sparkle stars (champions + magic) */}
      <path d={sparkle(34, 34, 2.6)} fill={light} />
      <path d={sparkle(46, 27, 3)} fill={light} />
      <path d={sparkle(60, 24, 4)} fill={light} />
      <path d={sparkle(74, 27, 3)} fill={light} />
      <path d={sparkle(86, 34, 2.6)} fill={light} />

      {/* Wand crossing behind the ball, with a spark at the tip */}
      <path d="M30 118 L90 86" stroke={gold} strokeWidth="2.2" strokeLinecap="round" />
      <path d="M30 118 L40 112.7" stroke={gold} strokeWidth="4" strokeLinecap="round" />
      <path d={sparkle(93, 84, 4.5)} fill={light} />

      {/* Spread wings */}
      <path
        d="M50 66 C38 62 24 52 18 38 C26 44 34 46 42 47 C34 50 33 56 38 60 C42 63 46 64 50 64 Z"
        fill={gold}
        fillOpacity="0.9"
      />
      <path
        d="M70 66 C82 62 96 52 102 38 C94 44 86 46 78 47 C86 50 87 56 82 60 C78 63 74 64 70 64 Z"
        fill={gold}
        fillOpacity="0.9"
      />

      {/* Owl body with chest feathers */}
      <path
        d="M50 68 C47 80 51 89 60 91 C69 89 73 80 70 68 Z"
        fill={field}
        stroke={light}
        strokeWidth="1.6"
      />
      <path
        d="M55 76 L60 79 L65 76 M55 82 L60 85 L65 82"
        fill="none"
        stroke={light}
        strokeWidth="1.2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />

      {/* Owl head with ear tufts */}
      <path
        d="M46 38 L52 46 C56 44 64 44 68 46 L74 38 L73 52 C73 63 67 70 60 70 C53 70 47 63 47 52 Z"
        fill={field}
        stroke={light}
        strokeWidth="1.8"
        strokeLinejoin="round"
      />
      <circle cx="54" cy="53" r="5" fill="none" stroke={light} strokeWidth="1.6" />
      <circle cx="66" cy="53" r="5" fill="none" stroke={light} strokeWidth="1.6" />
      <circle cx="54" cy="53" r="2" fill={light} />
      <circle cx="66" cy="53" r="2" fill={light} />
      <path d="M58.4 58.5 L60 62.5 L61.6 58.5 Z" fill={gold} />

      {/* Football, held by the talons */}
      <circle cx="60" cy="102" r="11" fill={field} stroke={gold} strokeWidth="2" />
      <path d="M60 96.5 L65.2 100.3 L63.2 106.4 H56.8 L54.8 100.3 Z" fill={gold} />
      <path
        d="M60 96.5 V91.5 M65.2 100.3 L70 98.6 M63.2 106.4 L66.3 110.4 M56.8 106.4 L53.7 110.4 M54.8 100.3 L50 98.6"
        stroke={gold}
        strokeWidth="1.2"
      />
      <path
        d="M54 91 L55 94.5 M60 91.5 V94.5 M66 91 L65 94.5"
        stroke={light}
        strokeWidth="1.6"
        strokeLinecap="round"
      />

      {/* Ribbon */}
      <path d="M12 132 L108 132 L101 141 L108 150 L12 150 L19 141 Z" fill={mono ? 'currentColor' : gold} />
      <path d="M12 132 L19 141 L12 150" fill="none" stroke={ink} strokeOpacity="0.35" strokeWidth="1" />
      <path d="M108 132 L101 141 L108 150" fill="none" stroke={ink} strokeOpacity="0.35" strokeWidth="1" />
      <text
        x="60"
        y="144.5"
        textAnchor="middle"
        fontSize="11"
        fontWeight="800"
        letterSpacing="4"
        fontFamily="'Segoe UI', system-ui, sans-serif"
        fill={ink}
      >
        GRIFFY
      </text>
    </svg>
  );
}
