import { useEffect, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Card, EmptyState, Field, PageHeader, Select } from '@griffy/ui';
import { apiFetch, apiObjectUrl } from '../api';
import { ErrorMessage, Loading } from '../components';
import type { AdminPage } from '../navigation';
import { useSeasons } from '../queries';
import { SharePanel } from './share-panel';

type ArtFormat = 'Square' | 'Story' | 'OpenGraph';

interface ArtRequest {
  kind: string;
  format: ArtFormat;
  seasonId: string | null;
  divisionId: string | null;
  group: string | null;
  matchId: string | null;
  playerA: string | null;
  playerB: string | null;
  drawId: string | null;
  round: number | null;
}

const formats: { id: ArtFormat; label: string }[] = [
  { id: 'Square', label: 'Feed (1080 × 1080)' },
  { id: 'Story', label: 'Story / status (1080 × 1920)' },
  { id: 'OpenGraph', label: 'Link (1200 × 630)' },
];

function query(request: ArtRequest, endpoint = '/api/arts') {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(request))
    if (value !== null && value !== '') params.set(key, String(value));
  return `${endpoint}?${params.toString()}`;
}

/**
 * Arts (PROMPT 08): ready-to-post images built only from confirmed data (results, tables, titles, draws).
 * Preview here, then share it with an editable caption (PROMPT 10) or download the PNG.
 */
export function ArtsPage({ page }: { page: AdminPage }) {
  const seasons = useSeasons();
  const eligible = (seasons.data ?? []).filter((s) => ['InProgress', 'Finished'].includes(s.status));
  const [seasonId, setSeasonId] = useState('');
  const selected = seasonId || eligible[0]?.id || '';

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      {seasons.isPending ? <Loading what="campeonatos" /> : null}
      {seasons.data && eligible.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="As artes aparecem com o campeonato em andamento."
        />
      ) : null}
      {eligible.length > 0 ? (
        <>
          <Field label="Campeonato" htmlFor="art-season" className="mb-4 max-w-md">
            <Select id="art-season" value={selected} onChange={(e) => setSeasonId(e.target.value)}>
              {eligible.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name} · {s.edition}
                </option>
              ))}
            </Select>
          </Field>
          {selected ? <ArtPicker key={selected} seasonId={selected} /> : null}
        </>
      ) : null}
    </>
  );
}

function ArtPicker({ seasonId }: { seasonId: string }) {
  const targets = useQuery({
    queryKey: ['arts', seasonId],
    queryFn: () =>
      apiFetch<{ targets: { label: string; request: ArtRequest }[] }>(`/api/seasons/${seasonId}/arts`),
  });
  const [index, setIndex] = useState(0);
  const [format, setFormat] = useState<ArtFormat>('Square');
  const target = targets.data?.targets[index];
  const path = target ? query({ ...target.request, format }) : null;
  const sharePath = target ? query({ ...target.request, format }, '/api/arts/share') : null;
  const fileName = `griffy-${(target?.request.kind ?? 'arte').toLowerCase()}-${format.toLowerCase()}.png`;
  const image = useQuery({
    queryKey: ['art', path],
    enabled: !!path,
    queryFn: () => apiObjectUrl(path ?? ''),
    staleTime: 60_000,
  });
  useEffect(() => {
    const url = image.data;
    return () => {
      if (url) URL.revokeObjectURL(url);
    };
  }, [image.data]);

  if (targets.isPending) return <Loading what="artes disponíveis" />;
  if (targets.isError) return <ErrorMessage error={targets.error} />;
  if (targets.data.targets.length === 0)
    return <p className="text-sm text-charcoal-400">Ainda não há dados confirmados para gerar artes.</p>;

  return (
    <div className="grid gap-6 lg:grid-cols-[24rem_1fr]">
      <Card className="flex h-fit flex-col gap-4">
        <Field label="Arte" htmlFor="art-target">
          <Select id="art-target" value={index} onChange={(e) => setIndex(Number(e.target.value))}>
            {targets.data.targets.map((t, i) => (
              <option key={`${t.label}-${String(i)}`} value={i}>
                {t.label}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Formato" htmlFor="art-format">
          <Select id="art-format" value={format} onChange={(e) => setFormat(e.target.value as ArtFormat)}>
            {formats.map((f) => (
              <option key={f.id} value={f.id}>
                {f.label}
              </option>
            ))}
          </Select>
        </Field>
        <p className="text-xs text-charcoal-400">
          Só entram dados confirmados: resultados oficiais, tabela derivada, títulos encerrados e sorteios
          confirmados.
        </p>
        {sharePath ? <SharePanel sharePath={sharePath} imageUrl={image.data} fileName={fileName} /> : null}
      </Card>
      <div className="flex items-start justify-center">
        {image.isPending ? <Loading what="arte" /> : null}
        <ErrorMessage error={image.error} />
        {image.data ? (
          <img
            src={image.data}
            alt={`Pré-visualização: ${target?.label ?? ''}`}
            className="max-h-[75vh] w-auto max-w-full rounded-lg border border-charcoal-700 shadow-2xl"
            data-testid="art-preview"
          />
        ) : null}
      </div>
    </div>
  );
}
