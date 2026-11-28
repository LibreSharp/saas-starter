import { http, HttpResponse } from 'msw'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { server } from '../../test/server'

const tokens = { accessToken: 'access-1', refreshToken: null, expiresAtUtc: '2030-01-01T00:00:00Z' }
const renewed = { accessToken: 'access-2', refreshToken: null, expiresAtUtc: '2030-01-01T00:00:00Z' }

// Loads the token modules afresh, as a page load (or a new tab) would.
async function loadPage() {
  vi.resetModules()
  return { ...(await import('./authTokens')), ...(await import('./client')) }
}

// Lets a BroadcastChannel message arrive.
const nextTick = () => new Promise((resolve) => setTimeout(resolve, 20))

describe('staying signed in across reloads and tabs (the refresh cookie)', () => {
  afterEach(() => localStorage.clear())

  it('signs back in with the cookie after a reload', async () => {
    let sent: unknown
    server.use(
      http.post('*/api/auth/refresh', async ({ request }) => {
        sent = { body: await request.json(), cookie: request.headers.get('X-Refresh-Token-Cookie') }
        return HttpResponse.json(renewed)
      }),
    )
    ;(await loadPage()).setTokens(tokens)

    const reloaded = await loadPage()
    expect(reloaded.getTokens()).toBeNull()
    expect(reloaded.isRestoring()).toBe(true)
    await reloaded.restoreSession()

    expect(sent).toEqual({ body: {}, cookie: 'true' })
    expect(reloaded.getTokens()).toEqual(renewed)
    expect(reloaded.isRestoring()).toBe(false)
  })

  it("doesn't ask the API on a page load in a browser that wasn't signed in", async () => {
    let asked = false
    server.use(
      http.post('*/api/auth/refresh', () => {
        asked = true
        return new HttpResponse(null, { status: 401 })
      }),
    )

    const page = await loadPage()
    expect(page.isRestoring()).toBe(false)
    await page.restoreSession()

    expect(asked).toBe(false)
  })

  it("stops waiting and forgets the session when the cookie's session has ended", async () => {
    server.use(http.post('*/api/auth/refresh', () => new HttpResponse(null, { status: 401 })))
    ;(await loadPage()).setTokens(tokens)

    const reloaded = await loadPage()
    await reloaded.restoreSession()

    expect(reloaded.getTokens()).toBeNull()
    expect(reloaded.isRestoring()).toBe(false)
    // The next page load doesn't ask again.
    expect((await loadPage()).isRestoring()).toBe(false)
  })

  it('keeps the refresh token out of every kind of browser storage', async () => {
    const page = await loadPage()
    page.setTokens({ ...tokens, refreshToken: 'should-never-be-stored' })

    const stored = [...Object.values(localStorage), ...Object.values(sessionStorage), document.cookie].join(' ')
    expect(stored).not.toContain('should-never-be-stored')
    expect(stored).not.toContain(tokens.accessToken)
  })

  it('signs out every tab when one signs out', async () => {
    const page = await loadPage()
    page.setTokens(tokens)
    const otherTab = new BroadcastChannel('auth')

    otherTab.postMessage('signed-out')
    await nextTick()

    expect(page.getTokens()).toBeNull()
    otherTab.close()
  })

  it('tells the other tabs when this one signs in or out', async () => {
    const page = await loadPage()
    const otherTab = new BroadcastChannel('auth')
    const heard: unknown[] = []
    otherTab.addEventListener('message', (event) => heard.push(event.data))

    page.setTokens(tokens)
    page.setTokens(renewed) // A refresh: still signed in, nothing to tell.
    page.setTokens(null)
    await nextTick()

    expect(heard).toEqual(['signed-in', 'signed-out'])
    otherTab.close()
  })

  it('signs in with the cookie when another tab signs in', async () => {
    server.use(http.post('*/api/auth/refresh', () => HttpResponse.json(renewed)))
    const page = await loadPage()
    const otherTab = new BroadcastChannel('auth')

    // The other tab signed in: the cookie is set, and the hint with it.
    localStorage.setItem('auth.signedIn', '1')
    otherTab.postMessage('signed-in')
    await vi.waitFor(() => expect(page.getTokens()).toEqual(renewed))
    otherTab.close()
  })
})
