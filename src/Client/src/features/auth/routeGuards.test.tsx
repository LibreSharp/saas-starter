import { act, screen } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { setRestoring, setTokens } from '../../lib/api/authTokens'
import { server } from '../../test/server'
import { GuestOnly, RequireAdmin, RequireAuth } from './routeGuards'
import { meHandler, renderWithAuth, signIn, testTokens } from './testing'

const routes = [
  { path: '/login', element: <p>Login page</p> },
  { path: '/todos', element: <p>Todos page</p> },
  {
    element: <RequireAuth />,
    children: [
      { path: '/settings', element: <p>Settings page</p> },
      { element: <RequireAdmin />, children: [{ path: '/admin', element: <p>Admin page</p> }] },
    ],
  },
  { element: <GuestOnly />, children: [{ path: '/register', element: <p>Register page</p> }] },
]

describe('route guards', () => {
  it('sends signed-out users to the login page', async () => {
    const { router } = renderWithAuth(routes, '/settings')

    expect(await screen.findByText('Login page')).toBeInTheDocument()
    expect(router.state.location.state).toMatchObject({ from: { pathname: '/settings' } })
  })

  it('waits while a reloaded page signs back in, instead of sending the user to log in', async () => {
    setRestoring(true)
    renderWithAuth(routes, '/settings')
    expect(screen.queryByText('Login page')).not.toBeInTheDocument()

    act(() => {
      signIn()
      setRestoring(false)
    })
    expect(await screen.findByText('Settings page')).toBeInTheDocument()
  })

  it('lets signed-in users through', async () => {
    signIn()
    renderWithAuth(routes, '/settings')
    expect(await screen.findByText('Settings page')).toBeInTheDocument()
  })

  it('sends signed-in users away from the signed-out pages', async () => {
    signIn()
    renderWithAuth(routes, '/register')
    expect(await screen.findByText('Todos page')).toBeInTheDocument()
  })

  it('keeps an account on the page that sets up two-factor authentication until it has it', async () => {
    setTokens({ ...testTokens, accessToken: `header.${btoa(JSON.stringify({ mfa_setup: 'true' }))}.signature` })
    renderWithAuth([{ element: <RequireAuth />, children: [{ path: '/todos', element: <p>Todos page</p> }, { path: '/settings/security', element: <p>Security page</p> }] }], '/todos')
    expect(await screen.findByText('Security page')).toBeInTheDocument()
  })

  const twoFactor = (neededForBackOffice: boolean) =>
    http.get('*/api/account/two-factor', () => HttpResponse.json({ enabled: false, recoveryCodesLeft: 0, neededForBackOffice }))

  it('shows the admin page only to admins', async () => {
    signIn()
    server.use(meHandler({ roles: ['Admin'] }), twoFactor(false))
    renderWithAuth(routes, '/admin')
    expect(await screen.findByText('Admin page')).toBeInTheDocument()
  })

  it('asks admins to set up two-factor authentication first when the app requires it', async () => {
    signIn()
    server.use(meHandler({ roles: ['Admin'] }), twoFactor(true))
    renderWithAuth(routes, '/admin')
    expect(await screen.findByRole('heading', { name: 'Set up two-factor authentication' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Go to Settings' })).toHaveAttribute('href', '/settings/security')
    expect(screen.queryByText('Admin page')).not.toBeInTheDocument()
  })

  it('shows not found to everyone else', async () => {
    signIn()
    server.use(meHandler({ roles: [] }))
    renderWithAuth(routes, '/admin')
    expect(await screen.findByText(/not found/i)).toBeInTheDocument()
    expect(screen.queryByText('Admin page')).not.toBeInTheDocument()
  })
})
