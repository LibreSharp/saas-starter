import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { Layout } from '../../components/Layout'
import { server } from '../../test/server'
import { meHandler, renderWithAuth, signIn } from '../auth/testing'
import { AccountConsentSync } from './AccountConsentSync'
import { consentCookie, resetConsentForTests } from './consent'
import { resetTagManagerForTests } from './tagManager'

function renderSite() {
  return renderWithAuth([
    {
      path: '/',
      element: (
        <>
          <AccountConsentSync />
          <Layout />
        </>
      ),
      children: [{ index: true, element: <p>Home</p> }],
    },
  ])
}

function cookie() {
  return document.cookie.split('; ').find((c) => c.startsWith(`${consentCookie}=`))?.split('=')[1] ?? null
}

// Records what's saved with the account.
function savesConsent() {
  const saved: unknown[] = []
  server.use(
    http.put('*/api/account/consent', async ({ request }) => {
      const body = (await request.json()) as Record<string, unknown>
      saved.push(body)
      return HttpResponse.json({ ...body, givenAt: '2026-11-29T10:00:00Z' })
    }),
  )
  return saved
}

describe('Cookie choices with an account', () => {
  beforeEach(() => {
    resetConsentForTests()
    resetTagManagerForTests()
    server.use(
      http.get('*/api/consent/options', () => HttpResponse.json({ googleTagManagerId: 'GTM-TEST123', version: 1 })),
    )
  })
  afterEach(() => {
    resetConsentForTests()
    resetTagManagerForTests()
  })

  it("uses the choice saved with the account, so another device doesn't ask again", async () => {
    signIn()
    server.use(meHandler({ consent: { version: 1, analytics: true, marketing: false, givenAt: '2026-11-01T00:00:00Z' } }))
    renderSite()

    await waitFor(() => expect(cookie()).toBe('1.1.0'))
    expect(screen.queryByRole('region', { name: 'Cookies' })).not.toBeInTheDocument()
  })

  it("saves this browser's choice when the account has none", async () => {
    document.cookie = `${consentCookie}=1.0.1; Path=/`
    signIn()
    server.use(meHandler())
    const saved = savesConsent()
    renderSite()

    await waitFor(() => expect(saved).toEqual([{ version: 1, analytics: false, marketing: true }]))
  })

  it('asks again, and saves the answer, when the account has a choice under an older policy', async () => {
    signIn()
    server.use(meHandler({ consent: { version: 0, analytics: true, marketing: true, givenAt: '2026-01-01T00:00:00Z' } }))
    const saved = savesConsent()
    renderSite()

    await userEvent.click(within(await screen.findByRole('region', { name: 'Cookies' })).getByRole('button', { name: 'Reject all' }))

    await waitFor(() => expect(saved).toEqual([{ version: 1, analytics: false, marketing: false }]))
  })

  it("keeps a signed-out visitor's choice in the browser only", async () => {
    renderSite()

    await userEvent.click(within(await screen.findByRole('region', { name: 'Cookies' })).getByRole('button', { name: 'Accept all' }))

    // Any request to save it would fail the test (no handler).
    expect(cookie()).toBe('1.1.1')
  })
})
