import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CircleCheck, CircleAlert, Upload } from 'lucide-react';
import { Badge, Button, Card, EmptyState, Field, PageHeader, TextArea, TextInput } from '@griffy/ui';
import {
  apiFetch,
  fieldError,
  getLocalToken,
  isTokenAutomatic,
  publicDataUrl,
  setLocalToken,
  uploadFile,
} from '../api';
import { ErrorMessage } from '../components';
import type { AdminPage } from '../navigation';
import { useFlaggedTerms } from '../queries';

function useApiHealth() {
  return useQuery({
    queryKey: ['health'],
    queryFn: () => apiFetch<{ status: string; environment?: string }>('/api/health'),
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
        <FlaggedTermsCard />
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
      <EmptyState icon={page.icon} title={page.emptyTitle} description="Em breve." />
    </>
  );
}

interface Brand {
  leagueName: string;
  tagline: string | null;
  instagram: string | null;
  logoPath: string | null;
  contactEmail: string | null;
}

/**
 * Brand: league name, tagline, logo and Instagram. The logo is the site and admin icon, appears in the header and on
 * every art; the Instagram profile goes on the arts, the share texts and the site footer.
 */
function BrandCard() {
  const brand = useQuery({ queryKey: ['brand'], queryFn: () => apiFetch<Brand>('/api/settings/brand') });
  if (brand.isPending) return <Card>Carregando marca…</Card>;
  if (brand.isError)
    return (
      <Card>
        <ErrorMessage error={brand.error} />
      </Card>
    );
  return (
    <BrandForm
      key={[
        brand.data.leagueName,
        brand.data.tagline,
        brand.data.instagram,
        brand.data.logoPath,
        brand.data.contactEmail,
      ].join('|')}
      initial={brand.data}
    />
  );
}

function BrandForm({ initial }: { initial: Brand }) {
  const [leagueName, setLeagueName] = useState(initial.leagueName);
  const [tagline, setTagline] = useState(initial.tagline ?? '');
  const [instagram, setInstagram] = useState(initial.instagram ?? '');
  const [contactEmail, setContactEmail] = useState(initial.contactEmail ?? '');
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<Brand>('/api/settings/brand', {
        method: 'PUT',
        json: {
          leagueName,
          tagline: tagline.trim() || null,
          instagram: instagram.trim() || null,
          contactEmail: contactEmail.trim() || null,
        },
      }),
  });
  const logo = useMutation({
    meta: { success: 'saved' },
    mutationFn: (file: File | null) =>
      file
        ? uploadFile<Brand>('/api/settings/brand/logo', file)
        : apiFetch<Brand>('/api/settings/brand/logo', { method: 'DELETE' }),
  });
  const logoUrl = publicDataUrl(initial.logoPath);
  return (
    <Card>
      <h2 className="font-display text-lg font-semibold">Marca</h2>
      <div className="mt-3 flex flex-wrap items-center gap-4">
        {logoUrl ? (
          <img src={logoUrl} alt="Logo da liga" className="size-20 rounded-lg object-contain" />
        ) : (
          <span className="flex size-20 items-center justify-center rounded-full border border-dashed border-charcoal-600 text-xs text-charcoal-400">
            Sem logo
          </span>
        )}
        <div className="flex flex-col gap-2">
          <label className="text-sm font-medium" htmlFor="brand-logo">
            Logo da liga
          </label>
          <input
            id="brand-logo"
            type="file"
            accept="image/png,image/jpeg,image/webp"
            className="text-sm text-charcoal-300 file:mr-3 file:rounded-lg file:border-0 file:bg-charcoal-800 file:px-3 file:py-1.5 file:text-ivory"
            disabled={logo.isPending}
            onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) logo.mutate(file);
              e.target.value = '';
            }}
          />
          <p className="text-xs text-charcoal-400">
            PNG, JPEG ou WebP, de preferência quadrado. Vira o ícone do site e aparece nas artes.
          </p>
          {logoUrl ? (
            <div>
              <Button variant="ghost" disabled={logo.isPending} onClick={() => logo.mutate(null)}>
                Remover logo
              </Button>
            </div>
          ) : null}
        </div>
      </div>
      <ErrorMessage error={logo.error} />
      <form
        className="mt-4 flex flex-col gap-3"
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
        <Field
          label="Instagram (opcional)"
          htmlFor="brand-instagram"
          hint="Só o nome do perfil, ex.: griffy.fc. Aparece nas artes, nos textos de compartilhar e no rodapé do site."
          error={fieldError(save.error, 'instagram')}
        >
          <TextInput
            id="brand-instagram"
            maxLength={31}
            placeholder="griffy.fc"
            value={instagram}
            onChange={(e) => setInstagram(e.target.value)}
          />
        </Field>
        <Field
          label="E-mail para pedidos de dados (opcional)"
          htmlFor="brand-email"
          hint="Fica público na página Privacidade do site, junto com o Instagram (LGPD: exportar ou excluir dados)."
          error={fieldError(save.error, 'contactEmail')}
        >
          <TextInput
            id="brand-email"
            type="email"
            maxLength={254}
            value={contactEmail}
            onChange={(e) => setContactEmail(e.target.value)}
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

/** E8: words flagged in names (offensive). Only a warning in Participantes and in the queue; nothing is refused. */
function FlaggedTermsCard() {
  const terms = useFlaggedTerms();
  if (!terms.data) return <ErrorMessage error={terms.error} />;
  return <FlaggedTermsForm key={terms.data.join('|')} initial={terms.data} />;
}

function FlaggedTermsForm({ initial }: { initial: string[] }) {
  const queryClient = useQueryClient();
  const [text, setText] = useState(initial.join('\n'));
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<{ terms: string[] }>('/api/settings/flagged-terms', {
        method: 'PUT',
        json: { terms: text.split('\n') },
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['flagged-terms'] }),
  });
  return (
    <Card>
      <h2 className="font-display text-lg font-semibold">Nomes sinalizados</h2>
      <p className="mt-1 text-sm text-charcoal-300">
        Uma palavra por linha. Nomes de jogadores, times e envios da fila que contêm uma delas aparecem com um
        aviso (acentos, maiúsculas e trocas como 4 por A são ignorados). Nada é recusado automaticamente.
      </p>
      <form
        className="mt-3 flex flex-col gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field label="Palavras" htmlFor="flagged-terms" error={fieldError(save.error, 'flaggedTerms')}>
          <TextArea id="flagged-terms" rows={5} value={text} onChange={(e) => setText(e.target.value)} />
        </Field>
        <div>
          <Button type="submit" disabled={save.isPending}>
            Salvar lista
          </Button>
        </div>
      </form>
    </Card>
  );
}
