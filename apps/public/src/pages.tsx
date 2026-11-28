import { Badge, Card, EmptyState, PageHeader } from '@griffy/ui';
import { DataNotPublishedError, useManifest } from './data';
import type { PublicPage } from './navigation';

const dateFormatter = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'long',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

export function HomePage({ page }: { page: PublicPage }) {
  const manifest = useManifest();

  return (
    <>
      <PageHeader
        eyebrow="Hub de competições EA SPORTS FC"
        title="Griffy Champions League"
        description={page.description}
      />
      {manifest.isPending ? (
        <p className="text-sm text-charcoal-300" role="status">
          Carregando dados publicados…
        </p>
      ) : manifest.isError ? (
        <EmptyState
          title={
            manifest.error instanceof DataNotPublishedError
              ? page.emptyTitle
              : 'Não foi possível carregar os dados'
          }
          description={
            manifest.error instanceof DataNotPublishedError
              ? 'Assim que o organizador publicar o primeiro campeonato, tudo aparece aqui.'
              : 'Tente novamente em alguns instantes.'
          }
        />
      ) : (
        <div className="grid gap-4 sm:grid-cols-2">
          <Card>
            <p className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">Liga</p>
            <p className="mt-2 font-display text-xl font-bold" data-testid="league-name">
              {manifest.data.league.name}
            </p>
            <p className="mt-3 text-sm text-charcoal-300">
              Última publicação: {dateFormatter.format(new Date(manifest.data.generatedAt))}
            </p>
          </Card>
          <Card>
            <p className="text-xs font-semibold uppercase tracking-[0.2em] text-gold-500">Campeonato atual</p>
            {manifest.data.currentSeason ? (
              <Badge className="mt-3">{manifest.data.currentSeason}</Badge>
            ) : (
              <p className="mt-2 text-sm text-charcoal-300">Nenhum campeonato em andamento.</p>
            )}
          </Card>
        </div>
      )}
    </>
  );
}

export function SectionPage({ page }: { page: PublicPage }) {
  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      <EmptyState
        icon={page.icon}
        title={page.emptyTitle}
        description="Conteúdo disponível quando o organizador publicar."
      />
    </>
  );
}
