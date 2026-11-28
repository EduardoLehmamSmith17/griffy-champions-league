import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CircleCheck, CircleAlert, Upload } from 'lucide-react';
import { Badge, Button, Card, EmptyState, PageHeader } from '@griffy/ui';
import { apiFetch, getLocalToken, isTokenAutomatic, setLocalToken } from '../api';
import type { AdminPage } from '../navigation';

function useApiHealth() {
  return useQuery({
    queryKey: ['health'],
    queryFn: () => apiFetch<{ status: string }>('/api/health'),
    retry: false,
  });
}

function ApiStatus() {
  const health = useApiHealth();
  if (health.isPending) return <p className="text-sm text-charcoal-300">Verificando API local…</p>;
  if (health.isError)
    return (
      <p className="flex items-center gap-2 text-sm text-warning">
        <CircleAlert aria-hidden="true" className="size-4" /> {health.error.message}
      </p>
    );
  return (
    <p className="flex items-center gap-2 text-sm text-success">
      <CircleCheck aria-hidden="true" className="size-4" /> API local conectada.
    </p>
  );
}

export function DashboardPage({ page }: { page: AdminPage }) {
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <div className="grid gap-4 md:grid-cols-2">
        <Card>
          <p className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">Sistema</p>
          <div className="mt-3">
            <ApiStatus />
          </div>
        </Card>
        <Card>
          <p className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">Campeonato ativo</p>
          <p className="mt-3 text-sm text-charcoal-300">{page.emptyTitle}.</p>
        </Card>
      </div>
    </>
  );
}

export function SettingsPage({ page }: { page: AdminPage }) {
  const queryClient = useQueryClient();
  const [token, setToken] = useState(() => getLocalToken() ?? '');
  const [saved, setSaved] = useState(false);

  const publish = useMutation({
    meta: { success: 'published' },
    mutationFn: () => apiFetch<{ publishedAt: string }>('/api/publication/manifest', { method: 'POST' }),
  });

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    setLocalToken(token);
    setSaved(true);
    void queryClient.invalidateQueries({ queryKey: ['health'] });
  }

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <div className="grid gap-4 lg:grid-cols-2">
        <Card>
          <h2 className="font-display text-lg font-semibold">Token local da API</h2>
          {isTokenAutomatic() ? (
            <p className="mt-1 rounded-lg border border-success/50 bg-success/10 px-3 py-2 text-sm text-success">
              Detectado automaticamente neste computador (modo desenvolvimento). Não precisa colar nada.
            </p>
          ) : (
            <p className="mt-1 text-sm text-charcoal-300">
              Gerado por <code className="font-mono text-gold-300">tools/setup-local.ps1</code>. Fica salvo
              somente neste navegador.
            </p>
          )}
          <form className={isTokenAutomatic() ? 'hidden' : 'mt-4 flex flex-col gap-3'} onSubmit={onSubmit}>
            <label className="text-sm font-medium" htmlFor="token">
              Token
            </label>
            <input
              id="token"
              type="password"
              autoComplete="off"
              spellCheck={false}
              className="rounded-lg border border-charcoal-600 bg-charcoal-900 px-3 py-2 font-mono text-sm text-ivory focus:border-gold-500"
              value={token}
              onChange={(event) => {
                setToken(event.target.value);
                setSaved(false);
              }}
            />
            <div className="flex items-center gap-3">
              <Button type="submit">Salvar token</Button>
              {saved ? <Badge>Salvo</Badge> : null}
            </div>
          </form>
          <div className="mt-4 border-t border-charcoal-700 pt-4">
            <ApiStatus />
          </div>
        </Card>
        <Card>
          <h2 className="font-display text-lg font-semibold">Publicação</h2>
          <p className="mt-1 text-sm text-charcoal-300">
            Envia o manifesto público para o storage configurado (pasta local em desenvolvimento, R2 em
            produção).
          </p>
          <div className="mt-4 flex flex-col items-start gap-3">
            <Button variant="outline" onClick={() => publish.mutate()} disabled={publish.isPending}>
              <Upload aria-hidden="true" className="size-4" /> Publicar agora
            </Button>
            {publish.isSuccess ? (
              <p className="text-sm text-success">
                Publicado em {new Date(publish.data.publishedAt).toLocaleString('pt-BR')}.
              </p>
            ) : null}
            {publish.isError ? <p className="text-sm text-danger">{publish.error.message}</p> : null}
          </div>
        </Card>
      </div>
    </>
  );
}

export function SectionPage({ page }: { page: AdminPage }) {
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <EmptyState
        icon={page.icon}
        title={page.emptyTitle}
        description={`Funcionalidade prevista no ${page.step} do PRD.`}
      />
    </>
  );
}
