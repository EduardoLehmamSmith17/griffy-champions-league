import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Download, Eye, Upload } from 'lucide-react';
import type { PublicHallOfFame, PublicRivalries } from '@griffy/contracts';
import {
  Button,
  Card,
  EmptyState,
  Field,
  PageHeader,
  PodiumCard,
  RankingCard,
  RivalryCard,
  RivalryRules,
  Tabs,
  TextArea,
  TextInput,
} from '@griffy/ui';
import { apiFetch, apiObjectUrl, fieldError } from '../api';
import { ErrorMessage, Loading } from '../components';
import type { AdminPage } from '../navigation';
import { toPersonOf } from '../people';
import type { HistoricalImportResult, HonoursSettings, WithNames } from '../types';

const useHallOfFame = () =>
  useQuery({
    queryKey: ['hall-of-fame'],
    queryFn: () => apiFetch<WithNames<PublicHallOfFame>>('/api/hall-of-fame'),
  });

/** Hall of Fame (PROMPT 07): same rankings as the public site, historical import and ranking settings. */
export function HallOfFamePage({ page }: { page: AdminPage }) {
  const hall = useHallOfFame();
  const [tab, setTab] = useState<'rankings' | 'import' | 'settings'>('rankings');
  const personOf = toPersonOf(hall.data?.people);

  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <Tabs
        label="Hall da Fama"
        active={tab}
        onChange={setTab}
        tabs={[
          { id: 'rankings', label: 'Rankings e campeões' },
          { id: 'import', label: 'Importar histórico' },
          { id: 'settings', label: 'Critérios' },
        ]}
      />
      {tab === 'rankings' ? (
        hall.isPending ? (
          <Loading what="Hall da Fama" />
        ) : hall.isError ? (
          <ErrorMessage error={hall.error} />
        ) : hall.data.data.podiums.length === 0 &&
          hall.data.data.rankings.every((r) => r.entries.length === 0) ? (
          <EmptyState
            icon={page.icon}
            title={page.emptyTitle}
            description="Encerre um campeonato (Calendário) ou importe o histórico para começar."
          />
        ) : (
          <div className="flex flex-col gap-8">
            {hall.data.data.podiums.length > 0 ? (
              <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
                {hall.data.data.podiums.map((p) => (
                  <PodiumCard key={`${p.season}-${p.division}`} podium={p} personOf={personOf} />
                ))}
              </div>
            ) : null}
            <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
              {hall.data.data.rankings.map((r) => (
                <RankingCard key={r.key} ranking={r} personOf={personOf} />
              ))}
            </div>
          </div>
        )
      ) : null}
      {tab === 'import' ? <HistoricalImport /> : null}
      {tab === 'settings' ? <SettingsForm /> : null}
    </>
  );
}

function HistoricalImport() {
  const queryClient = useQueryClient();
  const [csv, setCsv] = useState('');
  const [source, setSource] = useState('');
  const [result, setResult] = useState<HistoricalImportResult | null>(null);
  const request = () => ({ csv, source });
  const preview = useMutation({
    mutationFn: () =>
      apiFetch<HistoricalImportResult>('/api/historical-import/preview', { method: 'POST', json: request() }),
    onSuccess: setResult,
  });
  const commit = useMutation({
    meta: { success: 'imported' },
    mutationFn: () =>
      apiFetch<HistoricalImportResult>('/api/historical-import/commit', { method: 'POST', json: request() }),
    onSuccess: async (data) => {
      setResult(data);
      await queryClient.invalidateQueries({ queryKey: ['hall-of-fame'] });
    },
  });

  async function downloadTemplate() {
    const url = await apiObjectUrl('/api/historical-import/template');
    const link = document.createElement('a');
    link.href = url;
    link.download = 'titulos-historicos-modelo.csv';
    link.click();
    URL.revokeObjectURL(url);
  }

  const valid =
    result !== null && result.fileErrors.length === 0 && result.rows.every((r) => r.errors.length === 0);
  return (
    <div className="flex flex-col gap-4">
      <Card className="flex flex-col gap-3">
        <p className="text-sm text-charcoal-300">
          Títulos de campeonatos jogados antes do sistema. Colunas: campeonato; divisao; versao; categoria
          (principal ou copa); peso (1 a 5); campeao; vice; terceiro; final (sim ou nao). Os jogadores
          precisam estar cadastrados com o mesmo nome. Nada é salvo enquanto houver erro.
        </p>
        <div>
          <Button variant="outline" onClick={() => void downloadTemplate()}>
            <Download aria-hidden="true" className="size-4" /> Baixar modelo
          </Button>
        </div>
        <Field
          label="Origem dos dados"
          htmlFor="h-source"
          hint="Ex.: planilha do grupo 2024"
          error={fieldError(preview.error, 'source')}
        >
          <TextInput
            id="h-source"
            value={source}
            maxLength={200}
            onChange={(e) => setSource(e.target.value)}
          />
        </Field>
        <Field label="Conteúdo do CSV" htmlFor="h-csv">
          <TextArea
            id="h-csv"
            rows={8}
            className="font-mono text-xs"
            value={csv}
            onChange={(e) => setCsv(e.target.value)}
          />
        </Field>
        <div className="flex flex-wrap gap-2">
          <Button
            variant="outline"
            onClick={() => preview.mutate()}
            disabled={preview.isPending || csv.trim() === ''}
          >
            <Eye aria-hidden="true" className="size-4" /> Pré-visualizar
          </Button>
          <Button onClick={() => commit.mutate()} disabled={!valid || commit.isPending}>
            <Upload aria-hidden="true" className="size-4" /> Importar
          </Button>
        </div>
        <ErrorMessage error={preview.error ?? commit.error} />
      </Card>
      {result ? (
        <Card className="overflow-x-auto p-0">
          {result.fileErrors.map((e) => (
            <p key={e} className="px-4 pt-3 text-sm text-danger">
              {e}
            </p>
          ))}
          <table className="w-full text-left text-sm">
            <thead className="text-xs uppercase tracking-wider text-charcoal-400">
              <tr>
                <th className="px-3 py-2">Linha</th>
                <th className="px-3 py-2">Campeonato</th>
                <th className="px-3 py-2">Pódio</th>
                <th className="px-3 py-2">Situação</th>
              </tr>
            </thead>
            <tbody>
              {result.rows.map((r) => (
                <tr key={r.line} className="border-t border-charcoal-800 align-top">
                  <td className="px-3 py-2 text-charcoal-400">{r.line}</td>
                  <td className="px-3 py-2">
                    {r.season} · {r.division} ({'★'.repeat(Math.max(0, Math.min(5, r.weight)))})
                  </td>
                  <td className="px-3 py-2">{r.podium.filter(Boolean).join(' · ')}</td>
                  <td className={r.errors.length > 0 ? 'px-3 py-2 text-danger' : 'px-3 py-2 text-success'}>
                    {r.errors.length > 0 ? r.errors.join(' ') : result.applied ? 'Importado' : 'Pronto'}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Card>
      ) : null}
    </div>
  );
}

function SettingsForm() {
  const queryClient = useQueryClient();
  const settings = useQuery({
    queryKey: ['settings'],
    queryFn: () => apiFetch<HonoursSettings>('/api/settings'),
  });
  if (settings.isPending) return <Loading what="critérios" />;
  if (settings.isError) return <ErrorMessage error={settings.error} />;
  return (
    <SettingsEditor
      initial={settings.data}
      onSaved={() =>
        Promise.all(
          [['settings'], ['hall-of-fame'], ['rivalries']].map((queryKey) =>
            queryClient.invalidateQueries({ queryKey }),
          ),
        )
      }
    />
  );
}

function SettingsEditor({ initial, onSaved }: { initial: HonoursSettings; onSaved: () => Promise<unknown> }) {
  const [rivalry, setRivalry] = useState(String(initial.rivalryMinimumMatches));
  const [ranking, setRanking] = useState(String(initial.rankingMinimumMatches));
  const save = useMutation({
    meta: { success: 'saved' },
    mutationFn: () =>
      apiFetch<HonoursSettings>('/api/settings', {
        method: 'PUT',
        json: { rivalryMinimumMatches: Number(rivalry), rankingMinimumMatches: Number(ranking) },
      }),
    onSuccess: onSaved,
  });
  return (
    <Card className="flex max-w-xl flex-col gap-4">
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          save.mutate();
        }}
      >
        <Field
          label="Mínimo de confrontos para rótulo de rivalidade"
          htmlFor="s-rivalry"
          hint="Abaixo disso o par aparece só com os números."
          error={fieldError(save.error, 'rivalryMinimumMatches')}
        >
          <TextInput
            id="s-rivalry"
            type="number"
            min={2}
            max={100}
            value={rivalry}
            onChange={(e) => setRivalry(e.target.value)}
          />
        </Field>
        <Field
          label="Mínimo de partidas para o ranking de aproveitamento"
          htmlFor="s-ranking"
          error={fieldError(save.error, 'rankingMinimumMatches')}
        >
          <TextInput
            id="s-ranking"
            type="number"
            min={1}
            max={200}
            value={ranking}
            onChange={(e) => setRanking(e.target.value)}
          />
        </Field>
        <ErrorMessage error={save.error} />
        <div>
          <Button type="submit" disabled={save.isPending}>
            Salvar critérios
          </Button>
        </div>
      </form>
    </Card>
  );
}

/** Rivalries (PROMPT 07): same data as the public site. */
export function RivalriesPage({ page }: { page: AdminPage }) {
  const rivalries = useQuery({
    queryKey: ['rivalries'],
    queryFn: () => apiFetch<WithNames<PublicRivalries>>('/api/rivalries'),
  });
  if (rivalries.isPending) return <Loading what="rivalidades" />;
  if (rivalries.isError) return <ErrorMessage error={rivalries.error} />;
  const { data } = rivalries.data;
  const personOf = toPersonOf(rivalries.data.people);
  return (
    <>
      <PageHeader eyebrow="Administração" title={page.label} description={page.description} />
      <div className="mb-4">
        <RivalryRules minimumMatches={data.minimumMatches} dominancePercent={data.dominancePercent} />
      </div>
      {data.rivalries.length === 0 ? (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Os confrontos aparecem com os resultados."
        />
      ) : (
        <div className="grid gap-4 lg:grid-cols-2">
          {data.rivalries.map((r) => (
            <RivalryCard key={`${r.playerA}-${r.playerB}`} rivalry={r} personOf={personOf} />
          ))}
        </div>
      )}
    </>
  );
}
