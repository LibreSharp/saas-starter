import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { Layout } from '../../components/Layout'
import { resetThemeForTests } from '../../lib/theme'
import { server } from '../../test/server'
import { meHandler, renderWithAuth, signIn } from '../auth/testing'
import { consentCookie, resetConsentForTests } from '../consent/consent'
import { resetTagManagerForTests } from '../consent/tagManager'
import { PreferencesSync } from './PreferencesSync'

function renderSite() {
  return renderWithAuth([
    {
      path: '/',
      element: (
        <>
          <PreferencesSync />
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

type Preferences = {
  consent?: { version: number; analytics: boolean; marketing: boolean; givenAt: string } | null
  theme?: string | null
}

function preferencesHandler(preferences: Preferences = {}) {
  return http.get('*/api/account/preferences', () => HttpResponse.json({ consent: null, theme: null, terms: null, ...preferences }))
}

// Records each preference saved, by path.
function savesPreferences() {
  const saved: { path: string; body: unknown }[] = []
  server.use(
    http.put('*/api/account/:preference', async ({ request, params }) => {
      const body = await request.json()
      saved.push({ path: String(params.preference), body })
      return HttpResponse.json({})
    }),
  )
  return saved
}

describe('Preferences with an account', () => {
  beforeEach(() => {
    resetConsentForTests()
    resetTagManagerForTests()
    resetThemeForTests()
    server.use(http.get('*/api/consent/options', () => HttpResponse.json({ googleTagManagerId: 'GTM-TEST123', version: 1 })))
  })
  afterEach(() => {
    resetConsentForTests()
    resetTagManagerForTests()
    resetThemeForTests()
  })

  it("uses the choices saved in the preferences, so another device doesn't ask again", async () => {
    signIn()
    server.use(
      meHandler(),
      preferencesHandler({ consent: { version: 1, analytics: true, marketing: false, givenAt: '2026-11-01T00:00:00Z' }, theme: 'dark' }),
    )
    renderSite()

    await waitFor(() => expect(cookie()).toBe('1.1.0'))
    expect(document.documentElement).toHaveClass('dark')
    expect(screen.getByRole('combobox', { name: 'Theme' })).toHaveValue('dark')
    expect(screen.queryByRole('region', { name: 'Cookies' })).not.toBeInTheDocument()
  })

  it("saves this browser's choices when the preferences have none", async () => {
    document.cookie = `${consentCookie}=1.0.1; Path=/`
    localStorage.setItem('theme', 'light')
    signIn()
    server.use(meHandler(), preferencesHandler())
    const saved = savesPreferences()
    renderSite()

    await waitFor(() =>
      expect(saved).toEqual(
        expect.arrayContaining([
          { path: 'consent', body: { version: 1, analytics: false, marketing: true } },
          { path: 'theme', body: { theme: 'light' } },
        ]),
      ),
    )
  })

  it('asks again, and saves the answer, when the saved consent is under an older policy', async () => {
    signIn()
    server.use(meHandler(), preferencesHandler({ consent: { version: 0, analytics: true, marketing: true, givenAt: '2026-01-01T00:00:00Z' } }))
    const saved = savesPreferences()
    renderSite()

    await userEvent.click(within(await screen.findByRole('region', { name: 'Cookies' })).getByRole('button', { name: 'Reject all' }))

    await waitFor(() => expect(saved).toContainEqual({ path: 'consent', body: { version: 1, analytics: false, marketing: false } }))
  })

  it('saves a theme chosen while signed in', async () => {
    signIn()
    server.use(meHandler(), preferencesHandler())
    const saved = savesPreferences()
    renderSite()
    await screen.findByText('Home')
    await waitFor(() => expect(screen.getByRole('combobox', { name: 'Theme' })).toBeInTheDocument())

    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Theme' }), 'dark')

    await waitFor(() => expect(saved).toContainEqual({ path: 'theme', body: { theme: 'dark' } }))
  })

  it("keeps a signed-out visitor's choices in the browser only", async () => {
    renderSite()

    await userEvent.click(within(await screen.findByRole('region', { name: 'Cookies' })).getByRole('button', { name: 'Accept all' }))
    await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Theme' }), 'light')

    // Any request to save them would fail the test (no handler).
    expect(cookie()).toBe('1.1.1')
    expect(localStorage.getItem('theme')).toBe('light')
  })
})

describe('Language and time zone with an account', () => {
  beforeEach(() => {
    resetConsentForTests()
    resetThemeForTests()
  })

  it("saves the browser's time zone when none is saved", async () => {
    signIn()
    server.use(meHandler(), preferencesHandler())
    const saved = savesPreferences()

    renderSite()

    await waitFor(() => expect(saved.find((s) => s.path === 'time-zone')).toBeDefined())
    expect(saved.find((s) => s.path === 'time-zone')?.body).toEqual({ timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone })
  })

  it('keeps the time zone they saved', async () => {
    signIn()
    server.use(meHandler(), preferencesHandler({ timeZone: 'Asia/Bangkok' } as Preferences))
    const saved = savesPreferences()

    renderSite()

    await screen.findByText('Home')
    await new Promise((resolve) => setTimeout(resolve, 50))
    expect(saved.find((s) => s.path === 'time-zone')).toBeUndefined()
  })
})
