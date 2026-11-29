import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { server } from '../../test/server'
import { renderWithAuth, signIn } from '../auth/testing'
import { TwoFactorSection } from './TwoFactorSection'

const codes = ['AAAAA-11111', 'BBBBB-22222']

describe('Two-factor authentication in Settings', () => {
  let status: { enabled: boolean; recoveryCodesLeft: number }

  beforeEach(() => {
    signIn()
    status = { enabled: false, recoveryCodesLeft: 0 }
    server.use(http.get('*/api/account/two-factor', () => HttpResponse.json(status)))
  })

  const renderSection = () => renderWithAuth([{ path: '/', element: <TwoFactorSection /> }])

  it('sets it up with a QR code and a code from the app, then shows the recovery codes once', async () => {
    let sentCode: unknown = null
    server.use(
      http.post('*/api/account/two-factor/setup', () =>
        HttpResponse.json({ sharedKey: 'abcd efgh ijkl mnop', authenticatorUri: 'otpauth://totp/App:ada%40example.com?secret=ABCDEFGHIJKLMNOP' }),
      ),
      http.post('*/api/account/two-factor/enable', async ({ request }) => {
        sentCode = await request.json()
        status = { enabled: true, recoveryCodesLeft: 2 }
        return HttpResponse.json({ recoveryCodes: codes })
      }),
    )
    renderSection()

    await userEvent.click(await screen.findByRole('button', { name: 'Set up two-factor authentication' }))
    expect(await screen.findByRole('img', { name: 'QR code for your authenticator app' })).toHaveAttribute('src', expect.stringMatching(/^data:image\/svg\+xml/))
    expect(screen.getByText('abcd efgh ijkl mnop')).toBeInTheDocument()

    await userEvent.type(screen.getByLabelText('2. Enter the 6-digit code the app shows.'), '123456')
    await userEvent.click(screen.getByRole('button', { name: 'Turn on' }))

    const list = await screen.findByRole('list', { name: 'Recovery codes' })
    expect(within(list).getAllByRole('listitem').map((item) => item.textContent)).toEqual(codes)
    expect(sentCode).toEqual({ code: '123456' })

    await userEvent.click(screen.getByRole('button', { name: 'I’ve saved them' }))
    expect(await screen.findByText('2 recovery codes left. Get new ones before you run out.')).toBeInTheDocument()
  })

  it('says when the code from the app is wrong', async () => {
    server.use(
      http.post('*/api/account/two-factor/setup', () => HttpResponse.json({ sharedKey: 'abcd', authenticatorUri: 'otpauth://totp/x?secret=ABCD' })),
      http.post('*/api/account/two-factor/enable', () =>
        HttpResponse.json({ status: 400, errors: { Code: ["That code didn't work."] } }, { status: 400 }),
      ),
    )
    renderSection()

    await userEvent.click(await screen.findByRole('button', { name: 'Set up two-factor authentication' }))
    await userEvent.type(await screen.findByLabelText('2. Enter the 6-digit code the app shows.'), '000000')
    await userEvent.click(screen.getByRole('button', { name: 'Turn on' }))

    expect(await screen.findByRole('alert')).toHaveTextContent("That code didn't work.")
  })

  it('turns it off with a code', async () => {
    status = { enabled: true, recoveryCodesLeft: 10 }
    let sent: unknown = null
    server.use(
      http.post('*/api/account/two-factor/disable', async ({ request }) => {
        sent = await request.json()
        status = { enabled: false, recoveryCodesLeft: 0 }
        return new HttpResponse(null, { status: 204 })
      }),
    )
    renderSection()

    expect(await screen.findByText('10 recovery codes left.')).toBeInTheDocument()
    const turnOff = screen.getByRole('button', { name: 'Turn off' })
    expect(turnOff).toBeDisabled()
    await userEvent.type(screen.getByLabelText(/To make a change/), '123456')
    await userEvent.click(turnOff)

    expect(await screen.findByRole('button', { name: 'Set up two-factor authentication' })).toBeInTheDocument()
    expect(sent).toEqual({ code: '123456' })
  })

  it('gets new recovery codes', async () => {
    status = { enabled: true, recoveryCodesLeft: 1 }
    server.use(http.post('*/api/account/two-factor/recovery-codes', () => HttpResponse.json({ recoveryCodes: codes })))
    renderSection()

    await userEvent.type(await screen.findByLabelText(/To make a change/), '123456')
    await userEvent.click(screen.getByRole('button', { name: 'Get new recovery codes' }))

    await waitFor(() => expect(screen.getByRole('list', { name: 'Recovery codes' })).toBeInTheDocument())
  })
})
