import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { resetThemeForTests } from '../../lib/theme'
import { server } from '../../test/server'
import { chooseConsent, resetConsentForTests, useConsent } from '../consent/consent'
import { authOptionsHandler, renderWithAuth, signIn } from '../auth/testing'
import { PreferencesSection } from './PreferencesSection'

function Editing() {
  const { editing } = useConsent(1)
  return editing ? <p>Choosing cookies</p> : null
}

function renderSection() {
  return renderWithAuth([
    {
      path: '/',
      element: (
        <>
          <PreferencesSection />
          <Editing />
        </>
      ),
    },
  ])
}

describe('Preferences in Settings', () => {
  beforeEach(() => signIn())
  afterEach(() => {
    resetConsentForTests()
    resetThemeForTests()
  })

  it('switches the theme', async () => {
    renderSection()

    const theme = await screen.findByRole('combobox', { name: 'Theme' })
    expect(theme).toHaveValue('system')
    await userEvent.selectOptions(theme, 'dark')

    expect(document.documentElement).toHaveClass('dark')
  })

  it('shows only the theme when analytics and terms are off', async () => {
    renderSection()

    await screen.findByRole('combobox', { name: 'Theme' })
    expect(screen.queryByText('Cookies')).not.toBeInTheDocument()
    expect(screen.queryByText('Terms')).not.toBeInTheDocument()
  })

  it('turns product news on and off, when the app asks about it', async () => {
    let saved: unknown
    let preferences = { productNews: { subscribed: false, chosenAt: '2026-11-01T00:00:00Z' } }
    server.use(
      authOptionsHandler({ productNews: true }),
      http.get('*/api/account/preferences', () => HttpResponse.json(preferences)),
      http.put('*/api/account/product-news', async ({ request }) => {
        saved = await request.json()
        preferences = { productNews: { subscribed: true, chosenAt: '2026-11-29T00:00:00Z' } }
        return HttpResponse.json(preferences.productNews)
      }),
    )
    renderSection()

    const news = await screen.findByRole('checkbox', { name: /Send me product news/ })
    expect(news).not.toBeChecked()
    await userEvent.click(news)

    expect(saved).toEqual({ subscribed: true })
    await waitFor(() => expect(news).toBeChecked())
  })

  it('describes the cookie choice and opens the cookie settings', async () => {
    server.use(http.get('*/api/consent/options', () => HttpResponse.json({ googleTagManagerId: 'GTM-ABC1234', version: 1 })))
    chooseConsent(1, { analytics: true, marketing: false })
    renderSection()

    expect(await screen.findByText('You accept analytics cookies, but not marketing cookies.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Cookie settings' }))

    expect(screen.getByText('Choosing cookies')).toBeInTheDocument()
  })

  it('shows when the terms were accepted', async () => {
    server.use(
      http.get('*/api/legal/options', () => HttpResponse.json({ termsUrl: '/terms', privacyUrl: '/privacy', version: 2 })),
      http.get('*/api/account/preferences', () =>
        HttpResponse.json({ consent: null, theme: null, terms: { version: 2, acceptedAt: '2026-03-04T12:00:00Z' } }),
      ),
    )
    renderSection()

    expect(await screen.findByText(new RegExp(`on ${new Date('2026-03-04T12:00:00Z').toLocaleDateString().replaceAll('/', '\\/')}`))).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'terms of service' })).toHaveAttribute('href', '/terms')
  })
})
