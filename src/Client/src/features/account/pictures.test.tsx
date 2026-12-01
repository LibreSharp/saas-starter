import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { beforeEach, describe, expect, it } from 'vitest'
import { server } from '../../test/server'
import { authOptionsHandler, meHandler, renderWithAuth, signIn } from '../auth/testing'
import { gravatarUrl, initials } from './pictures'
import { PreferenceSettings, ProfileSettings, SecuritySettings } from './SettingsPage'

// Every Settings tab at once, so each test finds its section without opening the tab.
function SettingsPage() {
  return (
    <>
      <ProfileSettings />
      <SecuritySettings />
      <PreferenceSettings />
    </>
  )
}

describe('initials', () => {
  it('takes the first letters of up to two words, or of the email', () => {
    expect(initials('Ada Lovelace')).toBe('AL')
    expect(initials('Ada King Lovelace')).toBe('AK')
    expect(initials('ada@example.com')).toBe('A')
    expect(initials('ada.lovelace@example.com')).toBe('AL')
  })
})

describe('gravatarUrl', () => {
  it('uses the SHA-256 hash of the trimmed, lower-case email, and asks for a 404 when there is none', async () => {
    expect(await gravatarUrl('  Test@Example.com ')).toBe(
      'https://gravatar.com/avatar/973dfe463ec85785f5f95af5ba3906eedb2d931c24e69824a89ea65dba4e813b?s=256&d=404',
    )
  })
})

describe('profile picture in Settings', () => {
  function renderSettings() {
    return renderWithAuth([{ path: '/settings', element: <SettingsPage /> }], '/settings')
  }

  beforeEach(() => {
    signIn()
    server.use(authOptionsHandler(), http.get('*/api/account/external-logins', () => HttpResponse.json([])))
  })

  it('offers to upload one, and says initials are shown without it', async () => {
    server.use(meHandler({ displayName: 'Ada Lovelace' }))
    renderSettings()

    expect(await screen.findByRole('button', { name: 'Upload picture' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Remove' })).not.toBeInTheDocument()
    expect(screen.getByText('Without one, your initials are shown.')).toBeInTheDocument()
    expect(screen.getAllByText('AL').length).toBeGreaterThan(0)
  })

  it('mentions Gravatar when the app shows them', async () => {
    server.use(meHandler(), authOptionsHandler({ gravatar: true }))
    renderSettings()

    expect(await screen.findByText(/your Gravatar is shown if you have one/)).toBeInTheDocument()
  })

  it('removes an uploaded picture', async () => {
    let removed = false
    server.use(
      meHandler({ pictureUrl: '/media/users/user-1/picture-0123456789abcdef0123456789abcdef.webp' }),
      http.delete('*/api/account/picture', () => {
        removed = true
        return HttpResponse.json({ userId: 'user-1', email: 'ada@example.com', displayName: null, roles: [], pictureUrl: null })
      }),
    )
    renderSettings()

    await userEvent.click(await screen.findByRole('button', { name: 'Remove' }))

    await waitFor(() => expect(removed).toBe(true))
    expect(await screen.findByRole('button', { name: 'Upload picture' })).toBeInTheDocument()
  })

  it('explains when the browser cannot open the chosen file', async () => {
    server.use(meHandler())
    renderSettings()
    await screen.findByRole('button', { name: 'Upload picture' })

    // jsdom can't decode pictures, as a browser couldn't decode a file that isn't one.
    await userEvent.upload(screen.getByLabelText('Choose a picture'), new File(['not a picture'], 'notes.png', { type: 'image/png' }))

    expect(await screen.findByText(/isn’t a picture this browser can open/)).toHaveAttribute('role', 'alert')
  })
})
