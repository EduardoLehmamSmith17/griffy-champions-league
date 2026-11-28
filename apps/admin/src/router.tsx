import { createRootRoute, createRoute, createRouter, Link, Outlet } from '@tanstack/react-router';
import { AppShell, EmptyState, PageHeader } from '@griffy/ui';
import { adminPages, type AdminPage } from './navigation';
import { CatalogPage } from './pages/catalog';
import { DrawPage } from './pages/draw';
import { DashboardPage, SectionPage, SettingsPage } from './pages/general';
import { ParticipantsPage } from './pages/participants';
import { SeasonsPage } from './pages/seasons';
import { PublicationFailedBanner } from './components';

function RootLayout() {
  return (
    <AppShell
      subtitle="Administração local"
      navItems={adminPages}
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
      footer="Somente nesta máquina · API em 127.0.0.1"
    >
      <PublicationFailedBanner />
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

function pageComponent(page: AdminPage) {
  if (page.to === '/') return () => <DashboardPage page={page} />;
  if (page.to === '/configuracoes') return () => <SettingsPage page={page} />;
  if (page.to === '/participantes') return () => <ParticipantsPage page={page} />;
  if (page.to === '/versoes-clubes') return () => <CatalogPage page={page} />;
  if (page.to === '/campeonatos') return () => <SeasonsPage page={page} />;
  if (page.to === '/sorteio') return () => <DrawPage page={page} />;
  return () => <SectionPage page={page} />;
}

const rootRoute = createRootRoute({ component: RootLayout, notFoundComponent: NotFound });

const routes = adminPages.map((page) =>
  createRoute({ getParentRoute: () => rootRoute, path: page.to, component: pageComponent(page) }),
);

export const router = createRouter({ routeTree: rootRoute.addChildren(routes) });
