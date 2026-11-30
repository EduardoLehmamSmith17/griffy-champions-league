import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Printer, Save } from 'lucide-react';
import {
  Badge,
  Button,
  Card,
  EmptyState,
  Field,
  Hint,
  PageHeader,
  SafeMarkdown,
  Select,
  TextArea,
  TextInput,
} from '@griffy/ui';
import { apiFetch, fieldError } from '../api';
import { ErrorMessage, Loading } from '../components';
import type { AdminPage } from '../navigation';
import { useSeasons } from '../queries';

interface RegulationVersion {
  number: number;
  createdAt: string;
  frozenAt: string | null;
  publicReason: string | null;
}

interface Regulation {
  seasonId: string;
  source: string;
  rendered: string;
  isDefault: boolean;
  isFrozen: boolean;
  canEdit: boolean;
  versions: RegulationVersion[];
}

const dateTime = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

/**
 * Regulation editor (PROMPT 09): Markdown with {{regras-do-motor}} filled in automatically from the season
 * configuration. Free edits until registrations close; then each change is a new public version with a reason.
 */
export function RegulationPage({ page }: { page: AdminPage }) {
  const seasons = useSeasons();
  const list = (seasons.data ?? []).filter((s) => !s.isArchived);
  const [seasonId, setSeasonId] = useState('');
  const selected = seasonId || list[0]?.id || '';
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      {seasons.isPending ? <Loading what="campeonatos" /> : null}
      {seasons.data && list.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Crie um campeonato para escrever o regulamento."
        />
      ) : null}
      {list.length > 0 ? (
        <>
          <Field label="Campeonato" htmlFor="reg-season" className="no-print mb-4 max-w-md">
            <Select id="reg-season" value={selected} onChange={(e) => setSeasonId(e.target.value)}>
              {list.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name} · {s.edition}
                </option>
              ))}
            </Select>
          </Field>
          {selected ? <RegulationEditor key={selected} seasonId={selected} /> : null}
        </>
      ) : null}
    </>
  );
}

function RegulationEditor({ seasonId }: { seasonId: string }) {
  const regulation = useQuery({
    queryKey: ['regulation', seasonId],
    queryFn: () => apiFetch<Regulation>(`/api/seasons/${seasonId}/regulation`),
  });
  if (regulation.isPending) return <Loading what="regulamento" />;
  if (regulation.isError) return <ErrorMessage error={regulation.error} />;
  return <Editor key={regulation.data.versions.length} regulation={regulation.data} />;
}

function Editor({ regulation }: { regulation: Regulation }) {
  const queryClient = useQueryClient();
  const [source, setSource] = useState(regulation.source);
  const [reason, setReason] = useState('');
  const dirty = source !== regulation.source;
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<Regulation>(`/api/seasons/${regulation.seasonId}/regulation`, {
        method: 'PUT',
        json: { markdown: source, publicReason: regulation.isFrozen ? reason : null },
      }),
    onSuccess: (data) => queryClient.setQueryData(['regulation', regulation.seasonId], data),
  });

  return (
    <div className="grid gap-6 xl:grid-cols-2">
      <Card className="no-print flex flex-col gap-3">
        <div className="flex flex-wrap items-center gap-2">
          {regulation.isDefault ? <Badge>Modelo padrão</Badge> : null}
          {regulation.isFrozen ? (
            <Badge className="border-gold-600">Congelado</Badge>
          ) : (
            <Badge>Rascunho</Badge>
          )}
          {!regulation.canEdit ? (
            <Badge className="border-charcoal-600 text-charcoal-300">Somente leitura</Badge>
          ) : null}
        </div>
        <Field
          label={
            <Hint label="Texto (Markdown)">
              {
                'Use {{regras-do-motor}} onde as regras do sistema devem aparecer: pontuação, desempates, WO, formato, mata-mata e clubes são preenchidos automaticamente.'
              }
            </Hint>
          }
          htmlFor="reg-source"
          error={fieldError(save.error, 'markdown')}
        >
          <TextArea
            id="reg-source"
            rows={24}
            className="font-mono text-xs"
            value={source}
            disabled={!regulation.canEdit}
            onChange={(e) => setSource(e.target.value)}
          />
        </Field>
        {regulation.isFrozen && regulation.canEdit ? (
          <Field
            label="Motivo público da nova versão"
            htmlFor="reg-reason"
            hint="As regras já foram congeladas: a mudança vira uma nova versão pública."
            error={fieldError(save.error, 'publicReason')}
          >
            <TextInput
              id="reg-reason"
              value={reason}
              maxLength={500}
              onChange={(e) => setReason(e.target.value)}
            />
          </Field>
        ) : null}
        <ErrorMessage error={save.error} />
        <div className="flex flex-wrap gap-2">
          <Button onClick={() => save.mutate()} disabled={!dirty || save.isPending || !regulation.canEdit}>
            <Save aria-hidden="true" className="size-4" />{' '}
            {regulation.isFrozen ? 'Publicar nova versão' : 'Salvar'}
          </Button>
          <Button variant="outline" onClick={() => window.print()}>
            <Printer aria-hidden="true" className="size-4" /> Exportar PDF
          </Button>
        </div>
        {regulation.versions.length > 0 ? (
          <ul className="flex flex-col gap-1 text-xs text-charcoal-300">
            {regulation.versions.map((v) => (
              <li key={v.number}>
                Versão {v.number} · {dateTime.format(new Date(v.createdAt))}
                {v.frozenAt ? ' · congelada' : ''}
                {v.publicReason ? ` — ${v.publicReason}` : ''}
              </li>
            ))}
          </ul>
        ) : null}
      </Card>
      <Card className="print-area">
        <SafeMarkdown markdown={dirty ? source : regulation.rendered} />
        {dirty ? (
          <p className="no-print mt-4 text-xs text-charcoal-400">
            Pré-visualização do texto em edição; as regras do sistema aparecem preenchidas depois de salvar.
          </p>
        ) : null}
      </Card>
    </div>
  );
}
