// The tokens a sign-in returns. In the browser the refresh token is never here: the API keeps it
// in an HttpOnly cookie that this code can't read (see client.ts and RefreshTokenCookie.cs), so
// an injected script can't steal it. refreshToken is only set by API clients that aren't
// browsers, which this one never is; it's typed to match the API's responses.
export interface AuthTokens {
  accessToken: string
  refreshToken?: string | null
  expiresAtUtc: string
}

// The access token lives only in this module, in each tab's memory. After a reload, or in a new
// tab, the client gets a new one with the cookie (restoreSession in client.ts).
let tokens: AuthTokens | null = null
let restoring = false
const listeners = new Set<() => void>()

// Whether this browser was signed in, so a page load only tries the cookie when there's probably
// one, rather than every visitor's first page asking the API (and getting a 401). Not a secret:
// it says nothing more than that someone signed in here.
const hintKey = 'auth.signedIn'
function readHint(): boolean {
  try {
    return localStorage.getItem(hintKey) === '1'
  } catch {
    return false
  }
}
function writeHint(signedIn: boolean): void {
  try {
    if (signedIn) localStorage.setItem(hintKey, '1')
    else localStorage.removeItem(hintKey)
  } catch {
    // Storage blocked (private mode, settings): new tabs and reloads ask the API anyway.
  }
}

export function wasSignedIn(): boolean {
  return readHint()
}

// Tells this browser's other tabs when the user signs in or out, so they follow straight away
// rather than on their next request. (Not while pre-rendering or where BroadcastChannel is missing.)
const channel = typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel('auth')
let signedInElsewhere: (() => void) | null = null
channel?.addEventListener('message', (event: MessageEvent) => {
  if (event.data === 'signed-out' && tokens) applyTokens(null)
  if (event.data === 'signed-in' && !tokens) signedInElsewhere?.()
})

// What to do when another tab signs in (client.ts: sign in here too, with the shared cookie).
export function onSignedInElsewhere(handler: () => void): void {
  signedInElsewhere = handler
}

export function getTokens(): AuthTokens | null {
  return tokens
}

function applyTokens(next: AuthTokens | null): void {
  tokens = next
  writeHint(next !== null)
  listeners.forEach((listener) => listener())
}

export function setTokens(next: AuthTokens | null): void {
  const changed = (tokens === null) !== (next === null)
  applyTokens(next)
  if (changed) channel?.postMessage(next ? 'signed-in' : 'signed-out')
}

// True while a page is signing back in with the cookie: pages that need a login wait rather than
// sending the user to /login.
export function isRestoring(): boolean {
  return restoring
}

export function setRestoring(value: boolean): void {
  restoring = value
  listeners.forEach((listener) => listener())
}

// A page loaded in a browser that was signed in starts out restoring the session, so the very
// first render waits instead of sending the user to /login. (Never while pre-rendering.)
restoring = typeof window !== 'undefined' && readHint()

function claimsOf(accessToken: string | null | undefined): { org?: string; mfa_setup?: string } {
  if (!accessToken) return {}
  try {
    const payload = accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')
    return JSON.parse(atob(payload)) as { org?: string; mfa_setup?: string }
  } catch {
    return {}
  }
}

// The organisation an access token is for (its "org" claim), or null without organisations or a
// readable token.
export function organisationIdOf(accessToken: string | null | undefined): string | null {
  return claimsOf(accessToken).org ?? null
}

// With Accounts:RequireTwoFactor: this account can do nothing until two-factor authentication is
// set up (the API's RequiredTwoFactor).
export function needsTwoFactorSetup(): boolean {
  return claimsOf(tokens?.accessToken).mfa_setup === 'true'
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
