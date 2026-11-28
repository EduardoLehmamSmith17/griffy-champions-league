import { createRootRoute, createRoute, createRouter, Link, Outlet } from '@tanstack/react-router';
import { AppShell, EmptyState, PageHeader } from '@griffy/ui';
import { publicPages } from './navigation';
import { HomePage, PlayersPage, SectionPage } from './pages';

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

const rootRoute = createRootRoute({ component: RootLayout, notFoundComponent: NotFound });

const routes = publicPages.map((page) =>
  createRoute({
    getParentRoute: () => rootRoute,
    path: page.to,
    component:
      page.to === '/'
        ? () => <HomePage page={page} />
        : page.to === '/jogadores'
          ? () => <PlayersPage page={page} />
          : () => <SectionPage page={page} />,
  }),
);

export const router = createRouter({ routeTree: rootRoute.addChildren(routes) });
