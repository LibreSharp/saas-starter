import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { server } from '../../test/server'

const tokens = { accessToken: 'access-1', refreshToken: 'refresh-1', expiresAtUtc: '2030-01-01T00:00:00Z' }
const renewed = { accessToken: 'access-2', refreshToken: 'refresh-2', expiresAtUtc: '2030-01-01T00:00:00Z' }

// Loads the token modules afresh, as a page load would, with VITE_TOKEN_STORAGE set to the mode.
async function loadPage(mode: 'memory' | 'session') {
  vi.stubEnv('VITE_TOKEN_STORAGE', mode)
  vi.resetModules()
  return { ...(await import('./authTokens')), ...(await import('./client')) }
}

describe('where the session is kept (VITE_TOKEN_STORAGE)', () => {
  afterEach(() => {
    sessionStorage.clear()
    vi.unstubAllEnvs()
  })

  it('keeps nothing in sessionStorage by default, so a reload signs out', async () => {
    const page = await loadPage('memory')
    page.setTokens(tokens)

    expect(sessionStorage.length).toBe(0)
    const reloaded = await loadPage('memory')
    expect(reloaded.isRestoring()).toBe(false)
    expect(reloaded.getTokens()).toBeNull()
  })

  it('with "session", keeps only the refresh token, and forgets it on logout', async () => {
    const page = await loadPage('session')

    page.setTokens(tokens)
    expect(Object.values({ ...sessionStorage })).toEqual(['refresh-1'])

    page.setTokens(null)
    expect(sessionStorage.length).toBe(0)
  })

  it('with "session", a reloaded page signs back in with the stored refresh token', async () => {
    let sent: unknown
    server.use(
      http.post('*/api/auth/refresh', async ({ request }) => {
        sent = await request.json()
        return HttpResponse.json(renewed)
      }),
    )
    ;(await loadPage('session')).setTokens(tokens)

    const reloaded = await loadPage('session')
    // Waiting, not signed out, until the refresh answers.
    expect(reloaded.isRestoring()).toBe(true)
    await reloaded.restoreSession()

    expect(sent).toEqual({ refreshToken: 'refresh-1' })
    expect(reloaded.getTokens()).toEqual(renewed)
    expect(reloaded.isRestoring()).toBe(false)
    expect(Object.values({ ...sessionStorage })).toEqual(['refresh-2'])
  })

  it('with "session", a refresh token the API refuses signs out and is forgotten', async () => {
    server.use(http.post('*/api/auth/refresh', () => new HttpResponse(null, { status: 401 })))
    ;(await loadPage('session')).setTokens(tokens)

    const reloaded = await loadPage('session')
    await reloaded.restoreSession()

    expect(reloaded.getTokens()).toBeNull()
    expect(reloaded.isRestoring()).toBe(false)
    expect(sessionStorage.length).toBe(0)
  })
})
