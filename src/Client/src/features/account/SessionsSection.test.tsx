import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { server } from '../../test/server'
import { meHandler, renderWithAuth, signIn } from '../auth/testing'
import { SessionsSection } from './SessionsSection'

const chrome = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36'
const iphone = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1'
const session = (id: string, userAgent: string, current: boolean) => ({
  id,
  userAgent,
  startedAt: '2026-11-01T10:00:00Z',
  lastActiveAt: '2026-11-29T10:00:00Z',
  current,
})

describe('Sessions in Settings', () => {
  let sessions: ReturnType<typeof session>[]
  let calls: string[]

  beforeEach(() => {
    signIn()
    calls = []
    sessions = [session('s1', chrome, true), session('s2', iphone, false), session('s3', iphone, false)]
    server.use(
      http.get('*/api/account/sessions', () => HttpResponse.json(sessions)),
      meHandler(),
      http.post('*/api/account/sessions/:id/sign-out', async ({ params, request }) => {
        const { password } = (await request.json()) as { password: string }
        calls.push(`sign out ${params.id} with ${password}`)
        sessions = sessions.filter((s) => s.id !== params.id)
        return new HttpResponse(null, { status: 204 })
      }),
      http.post('*/api/account/sessions/sign-out-others', () => {
        calls.push('others')
        sessions = sessions.filter((s) => s.current)
        return new HttpResponse(null, { status: 204 })
      }),
    )
  })

  const renderSection = () => renderWithAuth([{ path: '/', element: <SessionsSection /> }])

  it('lists the devices, marking this one, which has no sign-out button', async () => {
    renderSection()

    const items = within(await screen.findByRole('list', { name: 'Sessions' })).getAllByRole('listitem')
    expect(items).toHaveLength(3)
    expect(within(items[0]).getByText('Chrome on Windows')).toBeInTheDocument()
    expect(within(items[0]).getByText('This device')).toBeInTheDocument()
    expect(within(items[0]).queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    expect(within(items[1]).getByText('Safari on iPhone')).toBeInTheDocument()
  })

  it('signs out one session', async () => {
    renderSection()

    const items = within(await screen.findByRole('list', { name: 'Sessions' })).getAllByRole('listitem')
    await userEvent.click(within(items[1]).getByRole('button', { name: 'Sign out' }))
    const form = await screen.findByRole('form', { name: 'To sign out, confirm it’s you.' })
    await userEvent.type(within(form).getByLabelText("Your password, to confirm it's you"), 'secret')
    await userEvent.click(within(form).getByRole('button', { name: 'Sign out' }))

    await waitFor(() => expect(within(screen.getByRole('list', { name: 'Sessions' })).getAllByRole('listitem')).toHaveLength(2))
    expect(calls).toEqual(['sign out s2 with secret'])
  })

  it('signs out everywhere else', async () => {
    renderSection()

    await userEvent.click(await screen.findByRole('button', { name: 'Sign out everywhere else' }))
    const form = await screen.findByRole('form', { name: 'To sign out, confirm it’s you.' })
    await userEvent.type(within(form).getByLabelText("Your password, to confirm it's you"), 'secret')
    await userEvent.click(within(form).getByRole('button', { name: 'Sign out everywhere else' }))

    await waitFor(() => expect(within(screen.getByRole('list', { name: 'Sessions' })).getAllByRole('listitem')).toHaveLength(1))
    expect(calls).toEqual(['others'])
    expect(screen.queryByRole('button', { name: 'Sign out everywhere else' })).not.toBeInTheDocument()
  })
})
