import { useState } from 'react';
import { Printer } from 'lucide-react';
import { Button, Card, EmptyState, Field, PageHeader, SafeMarkdown, Select } from '@griffy/ui';
import { useRegulations, useSeasons, useShownSeason } from './data';
import type { PublicPage } from './navigation';

const dateFormatter = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeZone: 'America/Sao_Paulo' });

/** Public regulation (PROMPT 09): frozen text of each edition, engine rules filled in, version history and PDF. */
export function RegulationPage({ page }: { page: PublicPage }) {
  const regulations = useRegulations();
  const seasons = useSeasons();
  const { season: shown } = useShownSeason();
  // A competition page links here with ?campeonato=<id>; only a published regulation id is ever selected.
  const [seasonId, setSeasonId] = useState(
    () => new URLSearchParams(window.location.search).get('campeonato') ?? '',
  );
  const list = regulations.data?.regulations ?? [];
  const selected = list.find((r) => r.seasonId === (seasonId || shown?.id)) ?? list[0];
  const nameOf = (id: string) => {
    const s = seasons.data?.seasons.find((x) => x.id === id);
    return s ? `${s.name} · ${s.edition}` : 'Campeonato';
  };

  if (regulations.isPending) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <p className="text-sm text-charcoal-300" role="status">
          Carregando regulamento…
        </p>
      </>
    );
  }

  if (!selected) {
    return (
      <>
        <PageHeader title={page.label} description={page.description} />
        <EmptyState
          icon={page.icon}
          title={regulations.isError ? 'Não foi possível carregar o regulamento' : page.emptyTitle}
          description="O regulamento aparece quando o organizador abre as inscrições."
        />
      </>
    );
  }

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <div className="no-print mb-4 flex flex-wrap items-end gap-3">
        {list.length > 1 ? (
          <Field label="Campeonato" htmlFor="reg-season" className="max-w-md">
            <Select id="reg-season" value={selected.seasonId} onChange={(e) => setSeasonId(e.target.value)}>
              {list.map((r) => (
                <option key={r.seasonId} value={r.seasonId}>
                  {nameOf(r.seasonId)}
                </option>
              ))}
            </Select>
          </Field>
        ) : null}
        <Button variant="outline" onClick={() => window.print()}>
          <Printer aria-hidden="true" className="size-4" /> Baixar PDF
        </Button>
      </div>
      <div className="grid gap-4 lg:grid-cols-[1fr_18rem]">
        <Card className="print-area">
          <SafeMarkdown markdown={selected.markdown} />
          <p className="mt-6 text-xs text-charcoal-400">
            {selected.isDefault
              ? 'Modelo padrão (ainda não editado pela organização).'
              : `Versão ${String(selected.version)}${selected.frozenAt ? ` · congelada em ${dateFormatter.format(new Date(selected.frozenAt))}` : ' · rascunho'}`}
          </p>
        </Card>
        {selected.history.length > 0 ? (
          <Card className="no-print h-fit">
            <h2 className="font-display text-lg font-semibold">Versões</h2>
            <ol
              className="mt-2 flex flex-col gap-2 text-sm text-charcoal-300"
              data-testid="regulation-history"
            >
              {selected.history.map((v) => (
                <li key={v.number}>
                  <span className="font-medium text-ivory">Versão {v.number}</span> ·{' '}
                  {dateFormatter.format(new Date(v.createdAt))}
                  {v.publicReason ? <span className="block text-xs">Motivo: {v.publicReason}</span> : null}
                </li>
              ))}
            </ol>
          </Card>
        ) : null}
      </div>
    </>
  );
}
