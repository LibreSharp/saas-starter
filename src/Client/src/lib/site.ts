// The site's address, for tags that search engines and link previews need in full (canonical, og:url,
// structured data). The build doesn't know it, so the pre-rendered HTML holds this placeholder and the
// API replaces it with the app's public address (App:ClientUrl, or the address the visitor used) when
// it serves the page. In the browser it's the address the page was loaded from.
export const sitePlaceholder = '__SITE_URL__'
export const siteUrl = typeof window === 'undefined' ? sitePlaceholder : window.location.origin
