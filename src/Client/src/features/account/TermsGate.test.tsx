import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { getTokens } from '../../lib/api/authTokens'
import { server } from '../../test/server'
import { RegisterPage } from '../auth/RegisterPage'
import { authOptionsHandler, renderWithAuth, signIn } from '../auth/testing'
import { TermsGate } from './TermsGate'

const terms = () => http.get('*/api/legal/options', () => HttpResponse.json({ termsUrl: '/terms', privacyUrl: '/privacy', version: 2 }))

function preferences(accepted: number | null) {
  return http.get('*/api/account/preferences', () =>
    HttpResponse.json({ consent: null, theme: null, terms: accepted === null ? null : { version: accepted, acceptedAt: '2026-01-01T00:00:00Z' } }),
  )
}

function renderApp() {
  return renderWithAuth([
    {
      path: '/',
      element: (
        <>
          <TermsGate />
          <p>Home</p>
        </>
      ),
    },
  ])
}

describe('Accepting the terms after signing in', () => {
  beforeEach(() => server.use(terms()))

  it('asks someone who has never accepted them', async () => {
    signIn()
    let saved: unknown = null
    let acceptedVersion: number | null = null
    server.use(
      http.get('*/api/account/preferences', () =>
        HttpResponse.json({ consent: null, theme: null, terms: acceptedVersion === null ? null : { version: acceptedVersion, acceptedAt: '2026-11-29T00:00:00Z' } }),
      ),
      http.put('*/api/account/terms', async ({ request }) => {
        saved = await request.json()
        acceptedVersion = 2
        return HttpResponse.json({ version: 2, acceptedAt: '2026-11-29T00:00:00Z' })
      }),
    )
    renderApp()

    const dialog = await screen.findByRole('alertdialog', { name: 'Accept our terms' })
    expect(screen.getByRole('link', { name: 'terms of service' })).toHaveAttribute('href', '/terms')
    expect(screen.getByRole('link', { name: 'privacy policy' })).toHaveAttribute('href', '/privacy')

    await userEvent.click(screen.getByRole('button', { name: 'Accept' }))

    expect(saved).toEqual({ version: 2 })
    await waitFor(() => expect(dialog).not.toBeInTheDocument())
  })

  it('asks again after they change', async () => {
    signIn()
    server.use(preferences(1))
    renderApp()

    expect(await screen.findByRole('alertdialog', { name: "We've updated our terms" })).toBeInTheDocument()
  })

  it('lets them sign out instead', async () => {
    signIn()
    server.use(preferences(null), http.post('*/api/auth/logout', () => new HttpResponse(null, { status: 204 })))
    renderApp()

    await userEvent.click(await screen.findByRole('button', { name: 'Sign out' }))

    await waitFor(() => expect(getTokens()).toBeNull())
  })

  it("doesn't ask someone who accepted the current version", async () => {
    signIn()
    let asked = false
    server.use(
      http.get('*/api/account/preferences', () => {
        asked = true
        return HttpResponse.json({ consent: null, theme: null, terms: { version: 2, acceptedAt: '2026-11-29T00:00:00Z' } })
      }),
    )
    renderApp()

    await waitFor(() => expect(asked).toBe(true))
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
  })
})

describe('Signing up with terms', () => {
  it('needs them accepted, and sends the version accepted', async () => {
    let sent: unknown = null
    server.use(
      terms(),
      authOptionsHandler(),
      http.post('*/api/auth/register', async ({ request }) => {
        sent = await request.json()
        return new HttpResponse(null, { status: 201 })
      }),
    )
    renderWithAuth([{ path: '/register', element: <RegisterPage /> }, { path: '/login', element: <p>Page /login</p> }], '/register')

    await userEvent.type(screen.getByPlaceholderText('Email'), 'ada@example.com')
    await userEvent.type(screen.getByPlaceholderText('Password'), 'P@ssword123!')
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Accept the terms of service and privacy policy to create an account.')
    expect(sent).toBeNull()

    await userEvent.click(screen.getByRole('checkbox', { name: /I agree to the terms of service and privacy policy/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByText('Page /login')).toBeInTheDocument()
    expect(sent).toEqual({ email: 'ada@example.com', password: 'P@ssword123!', acceptedTermsVersion: 2, productNews: false })
  })
})
