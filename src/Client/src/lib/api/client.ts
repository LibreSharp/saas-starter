import createClient from 'openapi-fetch'
import type { paths } from './schema'
import {
  getOrganisationId,
  getTokens,
  onSignedInElsewhere,
  organisationIdOf,
  setRestoring,
  setTokens,
  wasSignedIn,
  type AuthTokens,
} from './authTokens'

// The page's own origin: the same as a relative URL in the browser, and resolvable in tests.
// (Empty when the build pre-renders a page in Node, which makes no requests.)
const baseUrl = typeof window === 'undefined' ? '' : window.location.origin

// fetch is looked up on each call (openapi-fetch would otherwise keep the one that existed when
// this module loaded), so the unit tests' fake API (MSW) sees the requests.
export const api = createClient<paths>({
  baseUrl,
  fetch: (request) => globalThis.fetch(request),
})

// Asks the API to keep the refresh token in its HttpOnly cookie rather than send it to this code
// (RefreshTokenCookie.cs). The API only reads the cookie when this header comes with it, which a
// page on another site can't add: that's what keeps other sites from using the cookie.
export const refreshCookieHeader = 'X-Refresh-Token-Cookie'

let refreshPromise: Promise<boolean> | null = null

// New tokens from the cookie. Every tab shares the cookie, so tabs take turns (a Web Lock): a tab
// refreshes with the cookie the previous one left, rather than two at once with the same one. The
// API allows that too, for a few seconds (its grace period), for browsers without Web Locks.
// Asks to stay in this tab's organisation: each tab can work in a different one.
function refreshWithCookie(): Promise<'refreshed' | 'refused' | 'failed'> {
  const refresh = async () => {
    try {
      const organisationId = getOrganisationId()
      // Plain fetch rather than the typed client: an app without accounts has no
      // /api/auth/refresh (and never gets here, having no tokens), so the API types that
      // `npm run gen:api` generates for it don't list it.
      const response = await globalThis.fetch(`${baseUrl}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', [refreshCookieHeader]: 'true' },
        credentials: 'same-origin',
        body: JSON.stringify(organisationId ? { organisationId } : {}),
      })
      // Only an answer about the token ends the session. Anything else that isn't OK (a 502 while
      // the app is being deployed, say) can be tried again.
      if ([400, 401, 403].includes(response.status)) return 'refused' as const
      if (!response.ok) return 'failed' as const
      setTokens((await response.json()) as AuthTokens)
      return 'refreshed' as const
    } catch {
      return 'failed' as const
    }
  }
  return typeof navigator !== 'undefined' && navigator.locks
    ? navigator.locks.request('auth.refresh', refresh)
    : refresh()
}

// Exchanges the cookie for new tokens (also used after leaving or deleting an organisation, to
// move the session to another). False if the session has ended, or the API couldn't be reached.
export async function refreshTokens(): Promise<boolean> {
  if (!getTokens()) return false

  if (!refreshPromise) {
    refreshPromise = refreshWithCookie()
      .then((result) => {
        // Refused: the session has ended (here and, as the cookie is shared, in every tab). A
        // network error isn't that: stay signed in and try again on the next request.
        if (result === 'refused') setTokens(null)
        return result === 'refreshed'
      })
      .finally(() => {
        refreshPromise = null
      })
  }

  return refreshPromise
}

// After Google or GitHub, which leave the new session's refresh token in the cookie
// (ExternalLoginPage). False if there's no session to use.
export async function signInWithCookie(): Promise<boolean> {
  return (await refreshWithCookie()) === 'refreshed'
}

// After a reload, in a new tab, or when another tab signs in: signs in with the cookie, if this
// browser was signed in. Pages that need a login wait meanwhile (isRestoring).
export async function restoreSession(): Promise<void> {
  if (getTokens() || !wasSignedIn()) return

  setRestoring(true)
  try {
    if ((await refreshWithCookie()) === 'refused') setTokens(null)
  } finally {
    setRestoring(false)
  }
}

onSignedInElsewhere(() => void restoreSession())

// With organisations: a request was refused because the user is no longer a member of the
// organisation it was for (removed, or the organisation was deleted), and refreshing moved the
// session to another of theirs. The request isn't repeated there; listeners tell the user.
const organisationLostListeners = new Set<() => void>()
export function onOrganisationLost(listener: () => void): () => void {
  organisationLostListeners.add(listener)
  return () => organisationLostListeners.delete(listener)
}

// A copy of each request, taken before it's sent: a body can only be sent once, so the retry
// after refreshing needs its own.
const copies = new WeakMap<Request, Request>()

api.use({
  onRequest({ request }) {
    request.headers.set(refreshCookieHeader, 'true')
    // The server answers in the language the person chose, which lib/i18n.ts keeps in <html lang>
    // (Localization/ on the server).
    request.headers.set('Accept-Language', document.documentElement.lang || 'en')
    const tokens = getTokens()
    if (tokens) {
      request.headers.set('Authorization', `Bearer ${tokens.accessToken}`)
      copies.set(request, request.clone())
    }
    return request
  },
  async onResponse({ request, response }) {
    // A refused refresh token must not trigger another refresh: that would wait on itself.
    const isRefresh = new URL(request.url).pathname === '/api/auth/refresh'
    if (response.status === 401 && !isRefresh && !request.headers.has('X-Retried-After-Refresh')) {
      const sentFor = organisationIdOf(request.headers.get('Authorization')?.replace(/^Bearer /, ''))
      const refreshed = await refreshTokens()
      if (refreshed && organisationIdOf(getTokens()?.accessToken) !== sentFor) {
        // Repeating it would act in a different organisation than the user chose, such as
        // adding their Todo to another team's list.
        organisationLostListeners.forEach((listener) => listener())
        return response
      }
      const retryRequest = copies.get(request)
      if (refreshed && retryRequest) {
        retryRequest.headers.set('X-Retried-After-Refresh', '1')
        const tokens = getTokens()
        if (tokens) {
          retryRequest.headers.set('Authorization', `Bearer ${tokens.accessToken}`)
        }
        return fetch(retryRequest)
      }
    }
    return response
  },
})
