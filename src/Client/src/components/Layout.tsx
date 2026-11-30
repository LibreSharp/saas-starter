import type { ReactNode } from 'react'
import { Link, NavLink, Outlet } from 'react-router'
import { cn } from '@/lib/utils'
import { CookieConsent, CookieSettingsLink } from '../features/consent/CookieConsent'
import { LegalLinks } from '../features/legal/LegalLinks'
import { ThemeSelect } from './ThemeSelect'
import { appName, PageMeta } from './PageMeta'

// A link in the header's navigation; highlighted on its current page.
export function NavItem({ to, children }: { to: string; children: ReactNode }) {
  return (
    <NavLink
      to={to}
      className={({ isActive }) =>
        cn('rounded-md px-2 py-1 text-sm', isActive ? 'bg-accent text-accent-foreground' : 'text-muted-foreground hover:text-foreground')
      }
    >
      {children}
    </NavLink>
  )
}

// The frame around every page: a header with the app name, navigation and (optionally) account
// actions, the current route's page in <Outlet />, a footer, and the cookie banner when the app
// uses analytics (features/consent).
export function Layout({ nav, actions }: { nav?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="flex min-h-screen flex-col bg-muted/40">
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
        Skip to content
      </a>
      <header className="border-b bg-background">
        {/* When the links and actions don't fit on one line (long names, a narrow screen), the
            actions wrap onto a second line rather than overlap the links. */}
        <div className="relative mx-auto flex max-w-3xl flex-wrap items-center gap-x-4 gap-y-2 px-6 py-3">
          <Link to="/" className="font-semibold">
            {appName}
          </Link>
          <nav className="flex grow items-center gap-1">{nav}</nav>
          {actions}
        </div>
      </header>
      <main id="main" tabIndex={-1} className="flex-1 outline-none">
        <Outlet />
      </main>
      <footer className="border-t bg-background">
        <div className="mx-auto flex max-w-3xl flex-wrap items-center justify-between gap-x-4 gap-y-2 px-6 py-4 text-sm text-muted-foreground">
          <span>{appName} · Built with Wolverine and React</span>
          <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
            <LegalLinks />
            <CookieSettingsLink />
            <ThemeSelect />
          </div>
        </div>
      </footer>
      <CookieConsent />
    </div>
  )
}
