import { useState, type ReactNode } from 'react';
import { Menu, X, type LucideIcon } from 'lucide-react';
import { cn } from './cn';
import { Emblem } from './Emblem';

export interface NavItem {
  to: string;
  label: string;
  icon: LucideIcon;
}

export interface NavLinkRenderProps {
  item: NavItem;
  className: string;
  activeClassName: string;
  onNavigate: () => void;
  children: ReactNode;
}

export interface AppShellProps {
  /** Small label under the brand name, e.g. "Administração" or the current season. */
  subtitle: string;
  navItems: readonly NavItem[];
  /** Router-agnostic link rendering, so the shell works with any router. */
  renderLink: (props: NavLinkRenderProps) => ReactNode;
  footer?: ReactNode;
  /** League logo uploaded by the organizer; without it the built-in emblem is shown. */
  logoUrl?: string | null;
  children: ReactNode;
}

const linkClass =
  'flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium text-charcoal-300 transition-colors hover:bg-charcoal-800 hover:text-ivory';
const activeLinkClass = 'bg-charcoal-800 text-gold-300 shadow-[inset_2px_0_0_var(--color-gold-500)]';

function Brand({ subtitle, logoUrl }: { subtitle: string; logoUrl?: string | null | undefined }) {
  return (
    <div className="flex items-center gap-3">
      {logoUrl ? (
        <img
          src={logoUrl}
          alt=""
          className="size-14 shrink-0 rounded-lg object-contain"
          data-testid="league-logo"
        />
      ) : (
        <Emblem title="" className="h-14" />
      )}
      <div className="leading-tight">
        <p className="font-display text-sm font-bold uppercase tracking-[0.18em] text-ivory">Griffy</p>
        <p className="text-[0.7rem] font-semibold uppercase tracking-[0.22em] text-gold-500">
          Champions League
        </p>
        <p className="mt-0.5 text-xs text-charcoal-400">{subtitle}</p>
      </div>
    </div>
  );
}

export function AppShell({ subtitle, navItems, renderLink, footer, logoUrl, children }: AppShellProps) {
  const [open, setOpen] = useState(false);
  const close = () => setOpen(false);

  const nav = (
    <nav aria-label="Navegação principal" className="flex flex-col gap-1">
      {navItems.map((item) => {
        const Icon = item.icon;
        return (
          <div key={item.to}>
            {renderLink({
              item,
              className: linkClass,
              activeClassName: activeLinkClass,
              onNavigate: close,
              children: (
                <>
                  <Icon aria-hidden="true" className="size-4 shrink-0" />
                  <span>{item.label}</span>
                </>
              ),
            })}
          </div>
        );
      })}
    </nav>
  );

  return (
    <div className="min-h-dvh bg-charcoal-900 lg:grid lg:grid-cols-[16rem_1fr]">
      {/* Desktop sidebar */}
      <aside className="sticky top-0 hidden h-dvh flex-col gap-8 overflow-y-auto border-r border-charcoal-700 bg-charcoal-950 p-5 lg:flex">
        <Brand subtitle={subtitle} logoUrl={logoUrl} />
        {nav}
        {footer ? <div className="mt-auto text-xs text-charcoal-400">{footer}</div> : null}
      </aside>

      {/* Mobile top bar */}
      <div className="sticky top-0 z-30 flex items-center justify-between border-b border-charcoal-700 bg-charcoal-950/95 px-4 py-3 backdrop-blur lg:hidden">
        <Brand subtitle={subtitle} logoUrl={logoUrl} />
        <button
          type="button"
          className="rounded-lg p-2 text-charcoal-300 hover:bg-charcoal-800 hover:text-ivory"
          aria-label={open ? 'Fechar menu' : 'Abrir menu'}
          aria-expanded={open}
          aria-controls="mobile-nav"
          onClick={() => setOpen((value) => !value)}
        >
          {open ? (
            <X aria-hidden="true" className="size-6" />
          ) : (
            <Menu aria-hidden="true" className="size-6" />
          )}
        </button>
      </div>

      {/* Mobile drawer */}
      <div
        id="mobile-nav"
        className={cn(
          'fixed inset-x-0 top-[4.25rem] z-20 max-h-[calc(100dvh-4.25rem)] overflow-y-auto border-b border-charcoal-700 bg-charcoal-950 p-4 lg:hidden',
          open ? 'block' : 'hidden',
        )}
      >
        {nav}
      </div>

      <main className="mx-auto w-full max-w-7xl px-3 py-5 sm:px-6 lg:px-10 lg:py-10 2xl:max-w-[100rem]">
        {children}
      </main>
    </div>
  );
}
