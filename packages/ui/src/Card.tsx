import type { HTMLAttributes } from 'react';
import { cn } from './cn';

export function Card({ className, ...props }: HTMLAttributes<HTMLDivElement>) {
  return (
    <div
      className={cn(
        'rounded-[var(--radius-card)] border border-charcoal-700 bg-charcoal-850 p-5 shadow-[0_1px_0_rgba(255,255,255,0.03)_inset]',
        className,
      )}
      {...props}
    />
  );
}

export function Badge({ className, ...props }: HTMLAttributes<HTMLSpanElement>) {
  return (
    <span
      className={cn(
        'inline-flex items-center rounded-full border border-gold-700 bg-charcoal-800 px-2.5 py-0.5 text-xs font-medium text-gold-300',
        className,
      )}
      {...props}
    />
  );
}
