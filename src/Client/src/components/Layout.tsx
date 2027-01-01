import { useState, type ComponentType, type ReactNode } from 'react'
import { Link, NavLink, Outlet } from 'react-router'
import { MenuIcon } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { cn } from '@/lib/utils'
import { Button } from '@/components/ui/button'
import { Sheet, SheetContent, SheetDescription, SheetTitle, SheetTrigger } from '@/components/ui/sheet'
import { CookieConsent, CookieSettingsLink } from '../features/consent/CookieConsent'
import { LegalLinks } from '../features/legal/LegalLinks'
import { ContentLinks } from '../features/content/ContentLinks'
import { LanguageSelect } from './LanguageSelect'
import { ThemeSelect } from './ThemeSelect'
import { appName } from '../lib/appName'
import { PageMeta } from './PageMeta'

// A link in the navigation, with an optional icon; highlighted on its current page (and the pages
// under it).
export function NavItem({ to, icon: Icon, children }: { to: string; icon?: ComponentType<{ className?: string }>; children: ReactNode }) {
  return (
    <NavLink
      to={to}
      className={({ isActive }) =>
        cn(
          'flex items-center gap-2.5 rounded-md px-2.5 py-2 text-sm transition-colors md:py-1.5',
          isActive
            ? 'bg-sidebar-accent font-medium text-sidebar-accent-foreground'
            : 'text-muted-foreground hover:bg-sidebar-accent/60 hover:text-foreground',
        )
      }
    >
      {Icon && <Icon className="size-4 shrink-0" aria-hidden="true" />}
      {children}
    </NavLink>
  )
}

// A labelled group of links in the app's sidebar ("Workspace", "Manage" …).
export function NavGroup({ label, children }: { label?: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5">
      {label && <div className="px-2.5 pt-4 pb-1 text-xs font-medium text-muted-foreground">{label}</div>}
      {children}
    </div>
  )
}

// The frame of the public pages (and of every page when the app has no accounts): a header with
// the app name, navigation and actions such as "Log in", the current route's page in <Outlet />,
// and the footer.
export function Layout({ nav, actions }: { nav?: ReactNode; actions?: ReactNode }) {
  const { t } = useTranslation()
  return (
    <Frame>
      <header className="border-b bg-background">
        <div className="mx-auto flex max-w-3xl items-center gap-x-4 px-6 py-3">
          <Link to="/" className="font-semibold">
            {appName}
          </Link>
          <nav aria-label={t('common.mainNavigation')} className="flex grow items-center gap-1">
            {nav}
          </nav>
          {actions}
        </div>
      </header>
      <main id="main" tabIndex={-1} className="flex-1 outline-none">
        <Outlet />
      </main>
      <Footer className="mx-auto max-w-3xl px-6" theme />
    </Frame>
  )
}

// The frame of the app for someone signed in: a sidebar with a switcher at the top (the
// organisation, or the app name), the navigation, and the account at the bottom; on narrow
// screens a top bar instead (the switcher, the account, and a menu button opening the navigation
// in a panel).
//   top: what heads the sidebar (OrganisationSwitcher); the app name when not given.
//   nav: NavGroups of NavItems. Add your own pages to it as the app grows.
//   account: the notifications and user menu.
export function AppShell({ top, nav, account }: { top?: ReactNode; nav: ReactNode; account: ReactNode }) {
  const { t } = useTranslation()
  return (
    <Frame className="md:grid md:grid-cols-[16rem_minmax(0,1fr)]">
      {/* One header: a row across the top on narrow screens, the sidebar from md up. */}
      <header className="sticky top-0 z-40 flex h-14 items-center gap-1 border-b bg-background px-2 md:h-screen md:flex-col md:items-stretch md:gap-2 md:self-start md:border-r md:border-b-0 md:border-sidebar-border md:bg-sidebar md:p-3">
        <MobileNavigation nav={nav} />
        <div className="flex h-10 min-w-0 flex-1 items-center md:flex-none">{top ?? <AppName />}</div>
        <nav aria-label={t('common.mainNavigation')} className="hidden md:-mx-1 md:flex md:flex-1 md:flex-col md:overflow-y-auto md:px-1">
          {nav}
        </nav>
        <div className="flex items-center gap-1 md:border-t md:border-sidebar-border md:pt-3">{account}</div>
      </header>
      <div className="flex min-w-0 flex-1 flex-col">
        <main id="main" tabIndex={-1} className="flex-1 outline-none">
          <Outlet />
        </main>
        <Footer className="w-full px-4 sm:px-6 md:px-10" plain />
      </div>
    </Frame>
  )
}

// The navigation on narrow screens: a menu button opening it in a panel from the left, closed
// again when a link in it is followed.
function MobileNavigation({ nav }: { nav: ReactNode }) {
  const { t } = useTranslation()
  const [open, setOpen] = useState(false)
  return (
    <Sheet open={open} onOpenChange={setOpen}>
      <SheetTrigger asChild>
        <Button variant="ghost" size="icon-sm" className="md:hidden" aria-label={t('common.menu')}>
          <MenuIcon aria-hidden="true" />
        </Button>
      </SheetTrigger>
      <SheetContent className="p-3">
        <SheetTitle className="sr-only">{t('common.menu')}</SheetTitle>
        <SheetDescription className="sr-only">{t('common.menuDescription')}</SheetDescription>
        <div className="flex h-10 items-center pr-8">
          <AppName />
        </div>
        <nav
          aria-label={t('common.mainNavigation')}
          className="-mx-1 flex flex-1 flex-col overflow-y-auto px-1"
          onClick={(event) => {
            if ((event.target as HTMLElement).closest('a')) setOpen(false)
          }}
        >
          {nav}
        </nav>
      </SheetContent>
    </Sheet>
  )
}

export function AppName() {
  return (
    <Link to="/" className="truncate px-2.5 font-semibold">
      {appName}
    </Link>
  )
}

// What every page sits in: the page's <title>, the skip link and the cookie banner.
function Frame({ className, children }: { className?: string; children: ReactNode }) {
  const { t } = useTranslation()
  return (
    <div className={cn('flex min-h-screen flex-col bg-muted/40', className)}>
      <PageMeta />
      {/* The first thing Tab reaches, shown only then: keyboard and screen reader users can jump
          past the header to the page (WCAG 2.4.1). */}
      <a
        href="#main"
        onClick={(event) => {
          event.preventDefault()
          document.getElementById('main')?.focus()
        }}
        className="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50 focus:rounded-md focus:bg-background focus:px-3 focus:py-2 focus:text-sm focus:shadow focus:ring-2 focus:ring-ring"
      >
        {t('common.skipToContent')}
      </a>
      {children}
      <CookieConsent />
    </div>
  )
}

// The year in the footer's copyright line: when the page was built or loaded.
const year = new Date().getFullYear()

// The footer: the legal links and cookie settings; on public pages the theme too (signed-in
// people choose it in Settings, where it's saved to their account).
//   plain: no band of its own (inside the app, under the page).
function Footer({ className, theme, plain }: { className?: string; theme?: boolean; plain?: boolean }) {
  const { t } = useTranslation()
  return (
    <footer className={cn(!plain && 'border-t bg-background')}>
      <div className={cn('flex flex-wrap items-center justify-between gap-x-4 gap-y-2 py-4 text-sm text-muted-foreground', className)}>
        <span>
          {t('footer.copyright', { year, appName })}
        </span>
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          <ContentLinks />
          <LegalLinks />
          <CookieSettingsLink />
          <LanguageSelect />
          {theme && <ThemeSelect />}
        </div>
      </div>
    </footer>
  )
}
