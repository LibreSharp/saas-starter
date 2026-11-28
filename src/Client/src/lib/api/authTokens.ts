export interface AuthTokens {
  accessToken: string
  refreshToken: string
  expiresAtUtc: string
}

// Where the session is kept, set by VITE_TOKEN_STORAGE in src/Client/.env:
//
// - "memory" (the default): tokens live only in this module, so nothing survives a page reload
//   and no injected script can read them from Web Storage. A reload means logging in again.
// - "session": the refresh token is also kept in this tab's sessionStorage, so a reload signs the
//   user back in (restoreSession in client.ts). An injected script could read it from there, and
//   duplicating the tab copies it: both tabs then use the same refresh token, which the API takes
//   as theft (reuse detection) and signs both out.
//
// The access token is only ever in memory either way.
export const keepsSessionAcrossReloads = import.meta.env.VITE_TOKEN_STORAGE === 'session'
const storageKey = 'auth.refreshToken'

let tokens: AuthTokens | null = null
let restoring = false
const listeners = new Set<() => void>()

export function getTokens(): AuthTokens | null {
  return tokens
}

export function setTokens(next: AuthTokens | null): void {
  tokens = next
  if (keepsSessionAcrossReloads) {
    try {
      if (next) sessionStorage.setItem(storageKey, next.refreshToken)
      else sessionStorage.removeItem(storageKey)
    } catch {
      // Storage blocked (private mode, settings): the session just won't survive a reload.
    }
  }
  listeners.forEach((listener) => listener())
}

// The refresh token kept from before a reload, with VITE_TOKEN_STORAGE=session.
export function storedRefreshToken(): string | null {
  if (!keepsSessionAcrossReloads) return null
  try {
    return sessionStorage.getItem(storageKey)
  } catch {
    return null
  }
}

// True while a reloaded page is signing back in with the stored refresh token: pages that need a
// login wait rather than sending the user to /login.
export function isRestoring(): boolean {
  return restoring
}

export function setRestoring(value: boolean): void {
  restoring = value
  listeners.forEach((listener) => listener())
}

// A page loaded with a stored session starts out restoring it, so the very first render waits
// instead of sending the user to /login. (Never while pre-rendering: there's no sessionStorage.)
restoring = storedRefreshToken() !== null

// The organisation an access token is for (its "org" claim), or null without organisations or a
// readable token.
export function organisationIdOf(accessToken: string | null | undefined): string | null {
  if (!accessToken) return null
  try {
    const payload = accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')
    return (JSON.parse(atob(payload)) as { org?: string }).org ?? null
  } catch {
    return null
  }
}

// The organisation the current access token is for. It changes when the user switches
// organisation, which is when the realtime connection reconnects and cached data is dropped.
let scopeFor: { token: string; organisationId: string | null } | null = null
export function getOrganisationId(): string | null {
  const token = tokens?.accessToken
  if (!token) return null
  if (scopeFor?.token !== token) {
    scopeFor = { token, organisationId: organisationIdOf(token) }
  }
  return scopeFor.organisationId
}

export function subscribeTokens(listener: () => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}
