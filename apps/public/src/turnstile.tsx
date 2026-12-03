import { useCallback, useEffect, useRef, useState } from 'react';

/**
 * Cloudflare Turnstile (ADR-007) loaded on demand, only on the invite page. The script is an external file allowed
 * by the CSP (script-src/frame-src https://challenges.cloudflare.com); nothing inline. Each token is single use: the
 * page calls `reset()` after every send.
 */
const SCRIPT_URL = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';

interface TurnstileApi {
  render: (
    element: HTMLElement,
    options: {
      sitekey: string;
      action: string;
      callback: (token: string) => void;
      'expired-callback': () => void;
      'error-callback': () => void;
      language: string;
    },
  ) => string;
  reset: (widgetId: string) => void;
  remove: (widgetId: string) => void;
}

declare global {
  interface Window {
    turnstile?: TurnstileApi;
  }
}

let loading: Promise<TurnstileApi> | null = null;

function loadTurnstile(): Promise<TurnstileApi> {
  if (window.turnstile) return Promise.resolve(window.turnstile);
  loading ??= new Promise<TurnstileApi>((resolve, reject) => {
    const script = document.createElement('script');
    script.src = SCRIPT_URL;
    script.async = true;
    script.onload = () => (window.turnstile ? resolve(window.turnstile) : reject(new Error('turnstile')));
    script.onerror = () => {
      loading = null;
      reject(new Error('turnstile'));
    };
    document.head.appendChild(script);
  });
  return loading;
}

export function useTurnstile(siteKey: string | undefined) {
  // Callback ref: the widget box may appear only after the page loaded the invite status.
  const [container, setContainer] = useState<HTMLDivElement | null>(null);
  const widget = useRef<string | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    if (!siteKey || !container) return undefined;
    let cancelled = false;
    const element = container;
    loadTurnstile()
      .then((api) => {
        if (cancelled) return;
        widget.current = api.render(element, {
          sitekey: siteKey,
          action: 'submit',
          language: 'pt-BR',
          callback: (value) => setToken(value),
          'expired-callback': () => setToken(null),
          'error-callback': () => setToken(null),
        });
      })
      .catch(() => {
        if (!cancelled) setFailed(true);
      });
    return () => {
      cancelled = true;
      if (widget.current && window.turnstile) window.turnstile.remove(widget.current);
      widget.current = null;
    };
  }, [siteKey, container]);

  const reset = useCallback(() => {
    setToken(null);
    if (widget.current && window.turnstile) window.turnstile.reset(widget.current);
  }, []);

  const element = (
    <div className="flex flex-col gap-1">
      <div ref={setContainer} data-testid="turnstile" />
      {failed ? (
        <p role="alert" className="text-xs text-danger">
          Não foi possível carregar a verificação anti-robô. Recarregue a página.
        </p>
      ) : null}
    </div>
  );

  return { element, token, reset };
}
