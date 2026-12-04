import { lazy, Suspense, type ComponentType } from 'react';
import { createRootRoute, createRoute, createRouter, Link, Outlet } from '@tanstack/react-router';
import { AppShell, EmptyState, PageHeader, useFavicon } from '@griffy/ui';
import { useQuery } from '@tanstack/react-query';
import { apiFetch, publicDataUrl } from './api';
import { Loading, PublicationFailedBanner } from './components';
import { adminPages, visibleAdminPages, type AdminPage } from './navigation';
import { SectionPage, SettingsPage } from './pages/general';

type PageProps = { page: AdminPage };

// Heavy pages are loaded on demand (code splitting keeps every chunk small).
const CatalogPage = lazy(() => import('./pages/catalog').then((m) => ({ default: m.CatalogPage })));
const ParticipantsPage = lazy(() =>
  import('./pages/participants').then((m) => ({ default: m.ParticipantsPage })),
);
const SeasonsPage = lazy(() => import('./pages/seasons').then((m) => ({ default: m.SeasonsPage })));
const DrawPage = lazy(() => import('./pages/draw').then((m) => ({ default: m.DrawPage })));
const DashboardPage = lazy(() => import('./pages/dashboard').then((m) => ({ default: m.DashboardPage })));
const StatsPage = lazy(() => import('./pages/stats').then((m) => ({ default: m.StatsPage })));
const HallOfFamePage = lazy(() => import('./pages/honours').then((m) => ({ default: m.HallOfFamePage })));
const RivalriesPage = lazy(() => import('./pages/honours').then((m) => ({ default: m.RivalriesPage })));
const ArtsPage = lazy(() => import('./pages/arts').then((m) => ({ default: m.ArtsPage })));
const RegulationPage = lazy(() => import('./pages/regulation').then((m) => ({ default: m.RegulationPage })));
const AuditPage = lazy(() => import('./pages/audit').then((m) => ({ default: m.AuditPage })));
const BackupsPage = lazy(() => import('./pages/audit').then((m) => ({ default: m.BackupsPage })));
const ClubsAndTeamsPage = lazy(() => import('./pages/teams').then((m) => ({ default: m.ClubsAndTeamsPage })));
const InboxPage = lazy(() => import('./pages/inbox').then((m) => ({ default: m.InboxPage })));
const EventsPage = lazy(() => import('./pages/events').then((m) => ({ default: m.EventsPage })));
const CalendarPage = lazy(() => import('./pages/calendar').then((m) => ({ default: m.CalendarPage })));

const pages: Record<string, ComponentType<PageProps>> = {
  '/': DashboardPage,
  '/configuracoes': SettingsPage,
  '/participantes': ParticipantsPage,
  '/clubes-e-times': ClubsAndTeamsPage,
  '/versoes': CatalogPage,
  '/campeonatos': SeasonsPage,
  '/eventos': EventsPage,
  '/sorteio': DrawPage,
  '/calendario': CalendarPage,
  '/inscricoes': InboxPage,
  '/regulamento': RegulationPage,
  '/transparencia': AuditPage,
  '/backups': BackupsPage,
  '/artes': ArtsPage,
  '/estatisticas': StatsPage,
  '/hall-da-fama': HallOfFamePage,
  '/rivalidades': RivalriesPage,
};

function RootLayout() {
  const brand = useQuery({
    queryKey: ['brand'],
    queryFn: () => apiFetch<{ logoPath: string | null }>('/api/settings/brand'),
  });
  const health = useQuery({
    queryKey: ['health'],
    queryFn: () => apiFetch<{ status: string; environment?: string }>('/api/health'),
    retry: false,
  });
  const staging = health.data?.environment === 'Staging';
  const logoUrl = publicDataUrl(brand.data?.logoPath);
  useFavicon(logoUrl);
  return (
    <AppShell
      subtitle={staging ? 'Ambiente de teste (MVP 2)' : 'Administração local'}
      logoUrl={logoUrl}
      navItems={visibleAdminPages()}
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
      {staging ? (
        <p
          className="mb-4 rounded-lg border border-gold-700/60 bg-charcoal-900 px-3 py-2 text-sm text-gold-300"
          data-testid="staging-banner"
          role="status"
        >
          Ambiente de teste do MVP 2: banco e site de prévia. Nada aqui vai para o site oficial.
        </p>
      ) : null}
      <PublicationFailedBanner />
      <Suspense fallback={<Loading what="página" />}>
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

function pageComponent(page: AdminPage) {
  const Page = pages[page.to] ?? SectionPage;
  return () => <Page page={page} />;
}

const rootRoute = createRootRoute({ component: RootLayout, notFoundComponent: NotFound });

const routes = adminPages.map((page) =>
  createRoute({ getParentRoute: () => rootRoute, path: page.to, component: pageComponent(page) }),
);

export const router = createRouter({ routeTree: rootRoute.addChildren(routes) });
