import { useId, useState, type ReactNode } from 'react';
import { Info } from 'lucide-react';
import { cn } from './cn';

/**
 * Short label with its explanation in a tooltip (hover, keyboard focus or tap). Lets screens use abbreviated,
 * clean wording while every term stays explained.
 */
export function Hint({
  label,
  children,
  className,
}: {
  label: ReactNode;
  children: string;
  className?: string;
}) {
  const id = useId();
  const [open, setOpen] = useState(false);

  return (
    <span className={cn('relative inline-flex items-center gap-1', className)}>
      {label}
      <button
        type="button"
        aria-describedby={id}
        aria-label={`O que é: ${children}`}
        className="rounded-full text-charcoal-400 hover:text-gold-300 focus-visible:text-gold-300"
        onMouseEnter={() => setOpen(true)}
        onMouseLeave={() => setOpen(false)}
        onFocus={() => setOpen(true)}
        onBlur={() => setOpen(false)}
        onClick={() => setOpen((o) => !o)}
      >
        <Info aria-hidden="true" className="size-3.5" />
      </button>
      <span
        id={id}
        role="tooltip"
        className={cn(
          'absolute left-0 top-full z-30 mt-1 w-64 rounded-lg border border-charcoal-600 bg-charcoal-950 p-2 text-xs font-normal normal-case tracking-normal text-charcoal-200 shadow-xl',
          open ? 'block' : 'hidden',
        )}
      >
        {children}
      </span>
    </span>
  );
}
