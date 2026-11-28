import { createRootRoute, createRoute, createRouter, Link, Outlet } from '@tanstack/react-router';
import { AppShell, EmptyState, PageHeader } from '@griffy/ui';
import { publicPages, type PublicPage } from './navigation';
import { HomePage, PlayersPage, SectionPage } from './pages';
import { GamesPage, TablesPage } from './results-page';
import { CurrentSeasonPage } from './season-page';
import { TransparencyPage } from './transparency-page';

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
      <Outlet />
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

export const router = createRouter({ routeTree: rootRoute.addChildren(routes) });
