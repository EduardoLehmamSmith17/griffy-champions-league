import { Link } from '@tanstack/react-router';
import { identityKindLabels, seasonStatusLabels } from '@griffy/contracts';
import { Avatar, Badge, Card, Emblem, EmptyState, PageHeader } from '@griffy/ui';
import { DataNotPublishedError, imageUrl, useCurrentSeason, useManifest, useParticipants } from './data';
import { HomePanel } from './home-panel';
import { MyHighlights } from './highlights';
import type { PublicPage } from './navigation';

const dateFormatter = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'long',
  timeStyle: 'short',
  timeZone: 'America/Sao_Paulo',
});

export function HomePage({ page }: { page: PublicPage }) {
  const { manifest, current } = useCurrentSeason();

  return (
    <>
      <section className="mb-8 flex flex-col items-center gap-6 rounded-[var(--radius-card)] border border-charcoal-700 bg-[radial-gradient(ellipse_at_top,var(--color-charcoal-700),var(--color-charcoal-950))] px-6 py-10 text-center sm:flex-row sm:text-left">
        <Emblem className="h-40 shrink-0 drop-shadow-[0_0_24px_rgba(201,164,92,0.25)]" />
        <div>
          <p className="text-xs font-semibold uppercase tracking-[0.3em] text-gold-500">
            Hub de competições EA SPORTS FC
          </p>
          <h1 className="mt-2 font-display text-3xl font-bold tracking-tight sm:text-4xl">
            {manifest.data?.league.name ?? 'Griffy Champions League'}
          </h1>
          <p className="mt-2 max-w-xl text-sm text-charcoal-300" data-testid="league-tagline">
            {manifest.data?.league.tagline ?? page.description}
          </p>
        </div>
      </section>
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
            {current ? (
              <>
                <p className="mt-2 font-display text-xl font-bold" data-testid="current-season">
                  {current.name} · {current.edition}
                </p>
                <Badge className="mt-3">{seasonStatusLabels[current.status]}</Badge>
              </>
            ) : (
              <p className="mt-2 text-sm text-charcoal-300">Nenhum campeonato em andamento.</p>
            )}
          </Card>
          <div className="sm:col-span-2">
            <MyHighlights />
          </div>
          <div className="sm:col-span-2">
            <HomePanel />
          </div>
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

export function PlayersPage({ page }: { page: PublicPage }) {
  const players = useParticipants();
  const manifest = useManifest();

  return (
    <>
      <PageHeader title={page.label} description={page.description} />
      {manifest.isPending || (manifest.isSuccess && players.isPending) ? (
        <p className="text-sm text-charcoal-300" role="status">
          Carregando jogadores…
        </p>
      ) : manifest.isError || players.isError ? (
        <EmptyState
          icon={page.icon}
          title={
            manifest.error instanceof DataNotPublishedError
              ? page.emptyTitle
              : 'Não foi possível carregar os jogadores'
          }
        />
      ) : players.data && players.data.participants.some((p) => !p.archived) ? (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3" aria-label="Jogadores">
          {players.data.participants
            .filter((p) => !p.archived)
            .map((player) => (
              <li key={player.id}>
                <Card className="flex h-full items-start gap-4">
                  <Avatar name={player.displayName} src={imageUrl(player.photoPath)} className="size-14" />
                  <div className="min-w-0">
                    <Link
                      to="/jogadores/$participantId"
                      params={{ participantId: player.id }}
                      className="block truncate font-display text-lg font-semibold hover:text-gold-300"
                      data-testid="player-name"
                    >
                      {player.displayName}
                    </Link>
                    {player.platforms.length > 0 ? (
                      <div className="mt-2 flex flex-wrap gap-1">
                        {player.platforms.map((platform) => (
                          <Badge key={platform.code}>{platform.name}</Badge>
                        ))}
                      </div>
                    ) : null}
                    {player.identities.length > 0 ? (
                      <dl className="mt-3 space-y-1 text-xs text-charcoal-300">
                        {player.identities.map((identity) => (
                          <div key={`${identity.kind}-${identity.value}`} className="flex gap-2">
                            <dt className="text-charcoal-400">{identityKindLabels[identity.kind]}</dt>
                            <dd className="truncate font-mono text-ivory">{identity.value}</dd>
                          </div>
                        ))}
                      </dl>
                    ) : null}
                  </div>
                </Card>
              </li>
            ))}
        </ul>
      ) : (
        <EmptyState
          icon={page.icon}
          title={page.emptyTitle}
          description="Conteúdo disponível quando o organizador publicar."
        />
      )}
    </>
  );
}
