import { screen, waitFor } from '@testing-library/react'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import { Layout } from '../../components/Layout'
import { server } from '../../test/server'
import { renderRoutes } from '../../test/render'

function renderSite() {
  return renderRoutes([{ path: '/', element: <Layout />, children: [{ index: true, element: <p>Home</p> }] }])
}

describe('Terms and privacy links', () => {
  it('are hidden when the app has none', async () => {
    let asked = false
    server.use(
      http.get('*/api/legal/options', () => {
        asked = true
        return HttpResponse.json({ termsUrl: null, privacyUrl: null, version: 1 })
      }),
    )
    renderSite()

    await waitFor(() => expect(asked).toBe(true))
    expect(screen.queryByRole('link', { name: 'Terms' })).not.toBeInTheDocument()
  })

  it('link to the documents in the footer', async () => {
    server.use(http.get('*/api/legal/options', () => HttpResponse.json({ termsUrl: '/terms', privacyUrl: 'https://example.com/privacy', version: 2 })))
    renderSite()

    expect(await screen.findByRole('link', { name: 'Terms' })).toHaveAttribute('href', '/terms')
    expect(screen.getByRole('link', { name: 'Privacy' })).toHaveAttribute('href', 'https://example.com/privacy')
  })
})
