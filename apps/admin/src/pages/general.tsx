import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CircleCheck, CircleAlert, Upload } from 'lucide-react';
import { Badge, Button, Card, EmptyState, Field, PageHeader, TextInput } from '@griffy/ui';
import { apiFetch, fieldError, getLocalToken, isTokenAutomatic, setLocalToken } from '../api';
import { ErrorMessage } from '../components';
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
        <BrandCard />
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

interface Brand {
  leagueName: string;
  tagline: string | null;
}

/** Brand (PROMPT 09): league name and tagline used by the site, the arts and the link previews. */
function BrandCard() {
  const brand = useQuery({ queryKey: ['brand'], queryFn: () => apiFetch<Brand>('/api/settings/brand') });
  if (brand.isPending) return <Card>Carregando marca…</Card>;
  if (brand.isError)
    return (
      <Card>
        <ErrorMessage error={brand.error} />
      </Card>
    );
  return <BrandForm key={brand.data.leagueName + (brand.data.tagline ?? '')} initial={brand.data} />;
}

function BrandForm({ initial }: { initial: Brand }) {
  const queryClient = useQueryClient();
  const [leagueName, setLeagueName] = useState(initial.leagueName);
  const [tagline, setTagline] = useState(initial.tagline ?? '');
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<Brand>('/api/settings/brand', {
        method: 'PUT',
        json: { leagueName, tagline: tagline.trim() || null },
      }),
    onSuccess: (data) => queryClient.setQueryData(['brand'], data),
  });
  return (
    <Card>
      <h2 className="font-display text-lg font-semibold">Marca</h2>
      <form
        className="mt-3 flex flex-col gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field label="Nome da liga" htmlFor="brand-name" error={fieldError(save.error, 'leagueName')}>
          <TextInput
            id="brand-name"
            required
            maxLength={80}
            value={leagueName}
            onChange={(e) => setLeagueName(e.target.value)}
          />
        </Field>
        <Field
          label="Frase de apresentação (opcional)"
          htmlFor="brand-tagline"
          hint="Aparece no início do site e nas pré-visualizações de link."
          error={fieldError(save.error, 'tagline')}
        >
          <TextInput
            id="brand-tagline"
            maxLength={140}
            value={tagline}
            onChange={(e) => setTagline(e.target.value)}
          />
        </Field>
        <ErrorMessage error={save.error} />
        <div>
          <Button type="submit" disabled={save.isPending}>
            Salvar marca
          </Button>
        </div>
      </form>
    </Card>
  );
}
