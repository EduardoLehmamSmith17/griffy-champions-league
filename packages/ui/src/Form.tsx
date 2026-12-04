import type {
  InputHTMLAttributes,
  KeyboardEvent,
  ReactNode,
  SelectHTMLAttributes,
  TextareaHTMLAttributes,
} from 'react';
import { cn } from './cn';

const control =
  'w-full rounded-lg border border-charcoal-600 bg-charcoal-900 px-3 py-2 text-sm text-ivory placeholder:text-charcoal-400 focus:border-gold-500 disabled:opacity-60 aria-[invalid=true]:border-danger';

export interface FieldProps {
  label: ReactNode;
  htmlFor: string;
  error?: string | undefined;
  hint?: string | undefined;
  children: ReactNode;
  className?: string;
}

/** Label + control + error message, wired for screen readers. */
export function Field({ label, htmlFor, error, hint, children, className }: FieldProps) {
  return (
    <div
      className={cn(
        'flex flex-col gap-1.5',
        // A field with an error is outlined in red, so the missing or invalid value is easy to spot.
        error && '[&_input]:border-danger [&_select]:border-danger [&_textarea]:border-danger',
        className,
      )}
    >
      <label htmlFor={htmlFor} className="text-sm font-medium text-ivory">
        {label}
      </label>
      {children}
      {hint && !error ? <p className="text-xs text-charcoal-400">{hint}</p> : null}
      {error ? (
        <p id={`${htmlFor}-error`} role="alert" className="text-xs text-danger">
          {error}
        </p>
      ) : null}
    </div>
  );
}

export function TextInput({ className, ...props }: InputHTMLAttributes<HTMLInputElement>) {
  return <input className={cn(control, className)} {...props} />;
}

export function TextArea({ className, ...props }: TextareaHTMLAttributes<HTMLTextAreaElement>) {
  return <textarea className={cn(control, 'min-h-24', className)} {...props} />;
}

export function Select({ className, ...props }: SelectHTMLAttributes<HTMLSelectElement>) {
  return <select className={cn(control, className)} {...props} />;
}

export interface CheckboxProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> {
  label: string;
}

export function Checkbox({ label, className, id, ...props }: CheckboxProps) {
  return (
    <label htmlFor={id} className={cn('inline-flex items-center gap-2 text-sm text-ivory', className)}>
      <input id={id} type="checkbox" className="size-4 accent-[var(--color-gold-500)]" {...props} />
      {label}
    </label>
  );
}

export interface TabsProps<T extends string> {
  tabs: readonly { id: T; label: string }[];
  active: T;
  onChange: (id: T) => void;
  label: string;
}

export function Tabs<T extends string>({ tabs, active, onChange, label }: TabsProps<T>) {
  // ARIA tabs pattern: only the active tab is in the Tab order; arrows, Home and End move and select.
  const onKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    const index = tabs.findIndex((tab) => tab.id === active);
    const last = tabs.length - 1;
    const next =
      event.key === 'ArrowRight'
        ? index >= last
          ? 0
          : index + 1
        : event.key === 'ArrowLeft'
          ? index <= 0
            ? last
            : index - 1
          : event.key === 'Home'
            ? 0
            : event.key === 'End'
              ? last
              : null;
    if (next === null) return;
    const target = tabs[next];
    if (!target) return;
    event.preventDefault();
    onChange(target.id);
    event.currentTarget.querySelectorAll<HTMLButtonElement>('[role="tab"]')[next]?.focus();
  };
  // With no matching active tab the first one stays reachable by Tab.
  const focusable = Math.max(
    0,
    tabs.findIndex((tab) => tab.id === active),
  );
  return (
    <div
      role="tablist"
      aria-label={label}
      onKeyDown={onKeyDown}
      className="mb-6 flex gap-1 overflow-x-auto overflow-y-hidden border-b border-charcoal-700 [scrollbar-width:none]"
    >
      {tabs.map((tab, i) => (
        <button
          key={tab.id}
          type="button"
          role="tab"
          aria-selected={active === tab.id}
          tabIndex={i === focusable ? 0 : -1}
          className={cn(
            '-mb-px shrink-0 whitespace-nowrap border-b-2 px-3 py-2 text-sm font-medium transition-colors sm:px-4',
            active === tab.id
              ? 'border-gold-500 text-gold-300'
              : 'border-transparent text-charcoal-300 hover:text-ivory',
          )}
          onClick={() => onChange(tab.id)}
        >
          {tab.label}
        </button>
      ))}
    </div>
  );
}
