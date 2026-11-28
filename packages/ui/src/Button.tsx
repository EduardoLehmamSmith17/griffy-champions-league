import type { ButtonHTMLAttributes } from 'react';
import { cn } from './cn';

export type ButtonVariant = 'primary' | 'outline' | 'ghost' | 'danger';

export interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant;
}

const variants: Record<ButtonVariant, string> = {
  primary:
    'bg-gold-500 text-charcoal-950 hover:bg-gold-400 disabled:bg-charcoal-600 disabled:text-charcoal-300',
  outline: 'border border-charcoal-600 text-ivory hover:border-gold-500 hover:text-gold-300',
  ghost: 'text-charcoal-300 hover:bg-charcoal-800 hover:text-ivory',
  danger: 'bg-danger text-ivory hover:brightness-110',
};

export function Button({ variant = 'primary', className, type = 'button', ...props }: ButtonProps) {
  return (
    <button
      type={type}
      className={cn(
        'inline-flex items-center justify-center gap-2 rounded-lg px-4 py-2 text-sm font-semibold transition-colors disabled:cursor-not-allowed',
        variants[variant],
        className,
      )}
      {...props}
    />
  );
}
