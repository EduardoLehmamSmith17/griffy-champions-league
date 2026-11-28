import { useEffect, useState } from 'react';
import { CircleAlert, CircleCheck, X } from 'lucide-react';
import { cn } from './cn';
import { currentToasts, subscribe, toast, type ToastItem } from './toast-store';

export function Toaster() {
  const [current, setCurrent] = useState<ToastItem[]>(currentToasts);
  useEffect(() => subscribe(setCurrent), []);

  return (
    <div
      aria-live="polite"
      aria-label="Notificações"
      className="pointer-events-none fixed bottom-4 right-4 z-50 flex w-[min(24rem,calc(100vw-2rem))] flex-col gap-2"
    >
      {current.map((t) => {
        const Icon = t.kind === 'success' ? CircleCheck : CircleAlert;
        return (
          <div
            key={t.id}
            role={t.kind === 'error' ? 'alert' : 'status'}
            className={cn(
              'pointer-events-auto flex items-start gap-3 rounded-lg border bg-charcoal-850 p-3 shadow-lg',
              t.kind === 'success' ? 'border-success/60' : 'border-danger/60',
            )}
          >
            <Icon
              aria-hidden="true"
              className={cn('mt-0.5 size-5 shrink-0', t.kind === 'success' ? 'text-success' : 'text-danger')}
            />
            <div className="min-w-0 flex-1 text-sm">
              <p className="font-medium text-ivory">{t.title}</p>
              {t.description ? <p className="mt-0.5 text-charcoal-300">{t.description}</p> : null}
            </div>
            <button
              type="button"
              aria-label="Fechar notificação"
              className="rounded p-1 text-charcoal-400 hover:text-ivory"
              onClick={() => toast.dismiss(t.id)}
            >
              <X aria-hidden="true" className="size-4" />
            </button>
          </div>
        );
      })}
    </div>
  );
}
