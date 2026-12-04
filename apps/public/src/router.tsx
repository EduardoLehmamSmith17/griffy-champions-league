import { lazy, Suspense } from 'react';
import { createRootRoute, createRoute, createRouter, Link, Outlet } from '@tanstack/react-router';
import { isFeatureOn } from '@griffy/contracts';
import { AppShell, EmptyState, PageHeader, useFavicon } from '@griffy/ui';
import { imageUrl, useManifest } from './data';
import { publicPages, type PublicPage } from './navigation';
import { HomePage, PlayersPage, SectionPage } from './pages';

// Pages other than the home are loaded on demand (code splitting keeps every chunk small).
const HallOfFamePage = lazy(() => import('./honours-page').then((m) => ({ default: m.HallOfFamePage })));
const RivalriesPage = lazy(() => import('./honours-page').then((m) => ({ default: m.RivalriesPage })));
const RegulationPage = lazy(() => import('./regulation-page').then((m) => ({ default: m.RegulationPage })));
const PlayerPage = lazy(() => import('./player-page').then((m) => ({ default: m.PlayerPage })));
const TeamPage = lazy(() => import('./team-page').then((m) => ({ default: m.TeamPage })));
const GamesPage = lazy(() => import('./results-page').then((m) => ({ default: m.GamesPage })));
const TablesPage = lazy(() => import('./results-page').then((m) => ({ default: m.TablesPage })));
const CurrentSeasonPage = lazy(() => import('./season-page').then((m) => ({ default: m.CurrentSeasonPage })));
const InvitePage = lazy(() => import('./invite-page').then((m) => ({ default: m.InvitePage })));
const EventsHubPage = lazy(() => import('./events-page').then((m) => ({ default: m.EventsHubPage })));
const EventPage = lazy(() => import('./events-page').then((m) => ({ default: m.EventPage })));
const LivePage = lazy(() => import('./events-page').then((m) => ({ default: m.LivePage })));
const PrivacyPage = lazy(() => import('./privacy-page').then((m) => ({ default: m.PrivacyPage })));
const RankingsPage = lazy(() => import('./rankings-page').then((m) => ({ default: m.RankingsPage })));
const CompetitionPage = lazy(() =>
  import('./competition-page').then((m) => ({ default: m.CompetitionPage })),
);
const MatchPage = lazy(() => import('./competition-page').then((m) => ({ default: m.MatchPage })));
const TransparencyPage = lazy(() =>
  import('./transparency-page').then((m) => ({ default: m.TransparencyPage })),
);

function RootLayout() {
  const manifest = useManifest();
  const league = manifest.data?.league;
  const logoUrl = imageUrl(league?.logoPath ?? null);
  useFavicon(logoUrl);
  return (
    <AppShell
      subtitle="Site oficial"
      logoUrl={logoUrl}
      navItems={publicPages.filter((p: PublicPage) => !p.feature || isFeatureOn(manifest.data, p.feature))}
      renderLink={({ item, className, activeClassName, onNavigate, children }) => (
        <Link
          to={item.to}
          className={className}
          activeProps={{ className: activeClassName, 'aria-current': 'page' }}
          activeOptions={{ exact: item.to === '/' }}
          onClick={onNavigate}
        >
          {children}
        </Link>
      )}
      footer={
        <>
          Dados oficiais publicados pelo organizador.
          {league?.instagram ? (
            <>
              {' '}
              Instagram:{' '}
              <a
                href={`https://www.instagram.com/${league.instagram}/`}
                target="_blank"
                rel="noopener noreferrer"
                className="text-gold-300 hover:underline"
                data-testid="league-instagram"
              >
                @{league.instagram}
              </a>
            </>
          ) : null}
        </>
      }
    >
      <Suspense
        fallback={
          <p className="text-sm text-charcoal-300" role="status">
            Carregando…
          </p>
        }
      >
        <Outlet />
      </Suspense>
    </AppShell>
  );
}

function NotFound() {
  return (
    <>
      <PageHeader title="Página não encontrada" />
      <EmptyState title="Este endereço não existe" description="Use o menu para navegar." />
    </>
  );
}

function pageComponent(page: PublicPage) {
  if (page.to === '/') return () => <HomePage page={page} />;
  if (page.to === '/campeonato') return () => <CurrentSeasonPage page={page} />;
  if (page.to === '/jogos') return () => <GamesPage page={page} />;
  if (page.to === '/tabelas') return () => <TablesPage page={page} />;
  if (page.to === '/hall-da-fama') return () => <HallOfFamePage page={page} />;
  if (page.to === '/rivalidades') return () => <RivalriesPage page={page} />;
  if (page.to === '/regulamento') return () => <RegulationPage page={page} />;
  if (page.to === '/jogadores') return () => <PlayersPage page={page} />;
  if (page.to === '/transparencia') return () => <TransparencyPage page={page} />;
  if (page.to === '/eventos') return () => <EventsHubPage page={page} />;
  if (page.to === '/ao-vivo') return () => <LivePage page={page} />;
  if (page.to === '/rankings') return () => <RankingsPage page={page} />;
  if (page.to === '/privacidade') return () => <PrivacyPage page={page} />;
  return () => <SectionPage page={page} />;
}

const rootRoute = createRootRoute({ component: RootLayout, notFoundComponent: NotFound });

const routes = publicPages.map((page) =>
  createRoute({
    getParentRoute: () => rootRoute,
    path: page.to,
    component: pageComponent(page),
  }),
);

const playerRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/jogadores/$participantId',
  component: PlayerPage,
});

const teamRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/times/$teamId',
  component: TeamPage,
});

// MVP 3 E5 (D25): event → competition → match.
const eventRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/eventos/$eventId',
  component: EventPage,
});
const competitionRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/campeonatos/$seasonId',
  component: CompetitionPage,
});
const matchRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/partidas/$matchId',
  component: MatchPage,
});

// MVP 2 (ADR-007): page reached only through a signed link (captain, player or participant); not in the menu.
const inviteRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '/convite',
  component: InvitePage,
});

export const router = createRouter({
  routeTree: rootRoute.addChildren([
    ...routes,
    playerRoute,
    teamRoute,
    eventRoute,
    competitionRoute,
    matchRoute,
    inviteRoute,
  ]),
});
