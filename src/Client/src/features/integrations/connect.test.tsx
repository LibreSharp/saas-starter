import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { server } from '../../test/server'
import { renderRoutes } from '../../test/render'
import { signIn } from '../auth/testing'
import { ConnectPage } from './ConnectPage'
import { ConnectionsSection } from './ConnectionsSection'

const address =
  '/connect/authorize?client_id=c1&redirect_uri=https%3A%2F%2Fassistant.example%2Fcallback&response_type=code&code_challenge=abc&code_challenge_method=S256&scope=mcp%3Aread&state=s1'

const prompt = { clientName: 'Claude', clientHost: null, returnsTo: 'https://assistant.example', returnsToThisComputer: false, scopes: ['mcp:read'], organisationId: 'org-1', organisationName: 'Acme' }

describe('ConnectPage', () => {
  const assign = vi.fn()

  beforeEach(() => {
    signIn()
    Object.defineProperty(window, 'location', { configurable: true, value: { ...window.location, assign } })
  })
  afterEach(() => assign.mockReset())

  it('shows what is asked, and sends the browser to the app after Allow', async () => {
    let sent: unknown
    server.use(
      http.post('*/api/oauth/authorization-request', async ({ request }) => {
        sent = await request.json()
        return HttpResponse.json(prompt)
      }),
      http.post('*/api/oauth/authorize', async ({ request }) => {
        const body = (await request.json()) as { approve: boolean }
        return HttpResponse.json({ redirectUrl: `https://assistant.example/callback?${body.approve ? 'code=xyz' : 'error=access_denied'}&state=s1` })
      }),
    )
    renderRoutes([{ path: '/connect/authorize', element: <ConnectPage /> }], address)

    expect(await screen.findByText('Claude')).toBeInTheDocument()
    expect(screen.getByText('Acme')).toBeInTheDocument()
    expect(screen.getByText(/It will send you back to https:\/\/assistant\.example/)).toBeInTheDocument()
    expect(screen.getByText('See your organisation’s data, without changing it.')).toBeInTheDocument()
    expect(sent).toMatchObject({ clientId: 'c1', redirectUri: 'https://assistant.example/callback', codeChallengeMethod: 'S256', scope: 'mcp:read', state: 's1' })

    await userEvent.click(screen.getByRole('button', { name: 'Allow' }))
    await waitFor(() => expect(assign).toHaveBeenCalledWith('https://assistant.example/callback?code=xyz&state=s1'))
  })

  it('names the site that describes the app, and warns about a program on this computer', async () => {
    server.use(
      http.post('*/api/oauth/authorization-request', () =>
        HttpResponse.json({ ...prompt, clientHost: 'claude.ai', returnsTo: 'http://localhost:4000', returnsToThisComputer: true }),
      ),
    )
    renderRoutes([{ path: '/connect/authorize', element: <ConnectPage /> }], address)

    expect(await screen.findByText('claude.ai')).toBeInTheDocument()
    expect(screen.getByText(/It’s a program on this computer/)).toBeInTheDocument()
  })

  it('sends the error when cancelled', async () => {
    server.use(
      http.post('*/api/oauth/authorization-request', () => HttpResponse.json(prompt)),
      http.post('*/api/oauth/authorize', () => HttpResponse.json({ redirectUrl: 'https://assistant.example/callback?error=access_denied&state=s1' })),
    )
    renderRoutes([{ path: '/connect/authorize', element: <ConnectPage /> }], address)

    await userEvent.click(await screen.findByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(assign).toHaveBeenCalledWith('https://assistant.example/callback?error=access_denied&state=s1'))
  })

  it('shows a problem with the request instead of asking', async () => {
    server.use(http.post('*/api/oauth/authorization-request', () => HttpResponse.json({ title: 'The address to return to isn’t one this app registered.', status: 400 }, { status: 400 })))
    renderRoutes([{ path: '/connect/authorize', element: <ConnectPage /> }], address)

    expect(await screen.findByRole('alert')).toHaveTextContent('isn’t one this app registered')
    expect(screen.queryByRole('button', { name: 'Allow' })).not.toBeInTheDocument()
  })
})

describe('ConnectionsSection', () => {
  beforeEach(() => signIn())

  it('lists connected apps and disconnects one', async () => {
    let connected = true
    server.use(
      http.get('*/api/oauth/connections', () =>
        HttpResponse.json(connected ? [{ id: 'g1', clientName: 'Claude', scopes: ['mcp:read', 'mcp:write'], organisationId: 'org-1', createdAt: '2026-12-01T00:00:00Z', lastUsedAt: null }] : []),
      ),
      http.delete('*/api/oauth/connections/g1', () => {
        connected = false
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderRoutes([{ path: '/', element: <ConnectionsSection /> }])

    expect(await screen.findByText('Claude')).toBeInTheDocument()
    expect(screen.getByText(/Read, Write/)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Disconnect' }))
    expect(await screen.findByText('You haven’t connected any apps.')).toBeInTheDocument()
  })
})
