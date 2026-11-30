import { lazy, Suspense } from 'react';
import { createRootRoute, createRoute, createRouter, Link, Outlet } from '@tanstack/react-router';
import { AppShell, EmptyState, PageHeader } from '@griffy/ui';
import { publicPages, type PublicPage } from './navigation';
import { HomePage, PlayersPage, SectionPage } from './pages';

// Pages other than the home are loaded on demand (code splitting keeps every chunk small).
const HallOfFamePage = lazy(() => import('./honours-page').then((m) => ({ default: m.HallOfFamePage })));
const RivalriesPage = lazy(() => import('./honours-page').then((m) => ({ default: m.RivalriesPage })));
const RegulationPage = lazy(() => import('./regulation-page').then((m) => ({ default: m.RegulationPage })));
const PlayerPage = lazy(() => import('./player-page').then((m) => ({ default: m.PlayerPage })));
const GamesPage = lazy(() => import('./results-page').then((m) => ({ default: m.GamesPage })));
const TablesPage = lazy(() => import('./results-page').then((m) => ({ default: m.TablesPage })));
const CurrentSeasonPage = lazy(() => import('./season-page').then((m) => ({ default: m.CurrentSeasonPage })));
const TransparencyPage = lazy(() =>
  import('./transparency-page').then((m) => ({ default: m.TransparencyPage })),
);

function RootLayout() {
  return (
    <AppShell
      subtitle="Site oficial"
      navItems={publicPages}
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
      footer="Dados oficiais publicados pelo organizador."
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

export const router = createRouter({ routeTree: rootRoute.addChildren([...routes, playerRoute]) });
