import { useEffect, useState, type ReactNode } from 'react';
import { CircleAlert, X } from 'lucide-react';
import { Button, Card } from '@griffy/ui';
import { PUBLICATION_FAILED_EVENT } from './api';

export function ErrorMessage({ error }: { error: unknown }) {
  if (!error) return null;
  const message = error instanceof Error ? error.message : 'Erro inesperado.';
  return (
    <p
      role="alert"
      className="flex items-center gap-2 rounded-lg border border-danger/40 bg-danger/10 px-3 py-2 text-sm text-danger"
    >
      <CircleAlert aria-hidden="true" className="size-4 shrink-0" /> {message}
    </p>
  );
}

export function Loading({ what }: { what: string }) {
  return (
    <p role="status" className="text-sm text-charcoal-300">
      Carregando {what}…
    </p>
  );
}

/** Side panel used for create/edit forms. */
export function Panel({
  title,
  onClose,
  children,
}: {
  title: string;
  onClose: () => void;
  children: ReactNode;
}) {
  return (
    <Card className="relative">
      <div className="mb-4 flex items-center justify-between gap-4">
        <h2 className="font-display text-lg font-semibold">{title}</h2>
        <Button variant="ghost" aria-label="Fechar" onClick={onClose} className="px-2">
          <X aria-hidden="true" className="size-4" />
        </Button>
      </div>
      {children}
    </Card>
  );
}

/** Shown when the API saved a change but the automatic publication failed (retry in Configurações). */
export function PublicationFailedBanner() {
  const [visible, setVisible] = useState(false);
  useEffect(() => {
    const show = () => setVisible(true);
    window.addEventListener(PUBLICATION_FAILED_EVENT, show);
    return () => window.removeEventListener(PUBLICATION_FAILED_EVENT, show);
  }, []);

  if (!visible) return null;
  return (
    <div
      role="alert"
      className="mb-6 flex items-center justify-between gap-4 rounded-lg border border-warning/50 bg-warning/10 px-4 py-3 text-sm text-warning"
    >
      <span>Alteração salva, mas a publicação automática falhou. Use “Publicar agora” em Configurações.</span>
      <Button variant="ghost" aria-label="Dispensar aviso" onClick={() => setVisible(false)} className="px-2">
        <X aria-hidden="true" className="size-4" />
      </Button>
    </div>
  );
}
