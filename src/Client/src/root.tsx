import { useEffect, type ReactNode } from 'react'
import { isRouteErrorResponse, Links, Meta, Scripts, ScrollRestoration } from 'react-router'
import { useTranslation } from 'react-i18next'
import { QueryClientProvider } from '@tanstack/react-query'
import { App } from './App'
import { appName } from './lib/appName'
import { Button } from './components/ui/button'
import { chooseLanguage } from './lib/i18n'
import { queryClient } from './lib/queryClient'
import { themeScript } from './lib/theme'
import './index.css'

// The HTML document around every page. The build renders the public pages into HTML with it
// (pre-rendering, see react-router.config.ts), so search engines and link previews see their
// content without running JavaScript; every other page starts from a fallback page that shows
// HydrateFallback until the app loads.
export function Layout({ children }: { children: ReactNode }) {
  return (
    // The theme script may add a class to <html> before the app loads (lib/theme.ts).
    <html lang="en" suppressHydrationWarning>
      <head>
        <meta charSet="UTF-8" />
        <script dangerouslySetInnerHTML={{ __html: themeScript }} />
        <meta name="viewport" content="width=device-width, initial-scale=1.0" />
        <link rel="icon" href="/favicon.ico" sizes="32x32" />
        <link rel="icon" type="image/svg+xml" href="/favicon.svg" />
        <link rel="apple-touch-icon" href="/apple-touch-icon.png" />
        {/* Each page sets its own <title> (components/PageMeta.tsx). The description and link
            preview are in `meta` below. */}
        <meta name="theme-color" content="#4f46e5" />
        <meta property="og:site_name" content="Api Host" />
        <Meta />
        <Links />
      </head>
      <body>
        {children}
        <ScrollRestoration />
        <Scripts />
      </body>
    </html>
  )
}

// For search results and link previews: describe your product here. A page's own `meta` (see
// features/content/contentRoute.ts) replaces these tags, so each is there once.
export function meta() {
  const description = 'Api Host: a full-stack app built with Wolverine and React.'
  return [
    { name: 'description', content: description },
    { property: 'og:type', content: 'website' },
    { property: 'og:title', content: appName },
    { property: 'og:description', content: description },
    { name: 'twitter:card', content: 'summary' },
  ]
}

export default function Root() {
  // After the first render, so it matches the pre-rendered English HTML (lib/i18n.ts).
  useEffect(() => {
    void chooseLanguage()
  }, [])
  return (
    <QueryClientProvider client={queryClient}>
      <App />
    </QueryClientProvider>
  )
}

// What a page that isn't pre-rendered shows until the app has loaded: nothing yet, kept out of
// search results (the page itself says otherwise once it loads, if it may be indexed).
export function HydrateFallback() {
  return (
    <>
      <title>{appName}</title>
      <meta name="robots" content="noindex" />
    </>
  )
}

// An error while rendering, or in loading a page's code (for example after a new deployment).
export function ErrorBoundary({ error }: { error: unknown }) {
  const { t } = useTranslation()
  const message = isRouteErrorResponse(error) ? `${error.status} ${error.statusText}` : t('errors.somethingWentWrong')
  return (
    <div className="mx-auto max-w-3xl px-6 py-16">
      <title>{`${message} · ${appName}`}</title>
      <meta name="robots" content="noindex" />
      <h1 className="mb-2 text-2xl font-semibold">{message}</h1>
      <Button variant="link" className="px-0" onClick={() => window.location.reload()}>
        {t('errors.reload')}
      </Button>
    </div>
  )
}
