import { useEffect, useId, useRef, type ReactNode } from 'react';
import { X } from 'lucide-react';
import { cn } from './cn';

export interface ModalProps {
  title: string;
  onClose: () => void;
  children: ReactNode;
  /** Wider dialogs for forms with many fields. */
  size?: 'md' | 'lg';
}

/**
 * Accessible modal dialog used by every create/edit form: Esc or the X closes it, focus moves inside on open and
 * returns to the previous element on close. Forms close it themselves after a successful save.
 */
export function Modal({ title, onClose, children, size = 'md' }: ModalProps) {
  const titleId = useId();
  const panel = useRef<HTMLDivElement>(null);
  const close = useRef(onClose);
  useEffect(() => {
    close.current = onClose;
  }, [onClose]);

  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    panel.current?.querySelector<HTMLElement>('input, select, textarea, button')?.focus();
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') close.current();
    };
    window.addEventListener('keydown', onKey);
    return () => {
      window.removeEventListener('keydown', onKey);
      previous?.focus();
    };
    // Runs once per opening: focus must not jump while the user types.
  }, []);

  return (
    <div className="fixed inset-0 z-40 flex items-start justify-center overflow-y-auto overscroll-contain bg-charcoal-950/80 p-0 backdrop-blur-sm sm:items-center sm:p-4">
      <div
        ref={panel}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        className={cn(
          'min-h-dvh w-full border-charcoal-700 bg-charcoal-850 px-4 pb-6 shadow-2xl sm:my-8 sm:min-h-0 sm:rounded-[var(--radius-card)] sm:border sm:px-5 sm:pb-5',
          size === 'lg' ? 'sm:max-w-3xl xl:max-w-4xl' : 'sm:max-w-xl',
        )}
      >
        <div className="sticky top-0 z-10 -mx-4 mb-4 flex items-center justify-between gap-4 border-b border-charcoal-700 bg-charcoal-850 px-4 py-3 sm:-mx-5 sm:px-5">
          <h2 id={titleId} className="font-display text-lg font-semibold">
            {title}
          </h2>
          <button
            type="button"
            aria-label="Fechar"
            onClick={onClose}
            className="rounded-lg p-1.5 text-charcoal-300 hover:bg-charcoal-800 hover:text-ivory"
          >
            <X aria-hidden="true" className="size-5" />
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}
