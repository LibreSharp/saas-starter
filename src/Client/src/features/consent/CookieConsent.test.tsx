import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { Layout } from '../../components/Layout'
import { server } from '../../test/server'
import { renderRoutes } from '../../test/render'
import { consentCookie, resetConsentForTests } from './consent'
import { resetTagManagerForTests, tagManagerOrigin } from './tagManager'

function analyticsOn(version = 1) {
  server.use(http.get('*/api/consent/options', () => HttpResponse.json({ googleTagManagerId: 'GTM-TEST123', version })))
}

function renderSite() {
  return renderRoutes([{ path: '/', element: <Layout />, children: [{ index: true, element: <p>Home</p> }] }])
}

const banner = () => screen.findByRole('region', { name: 'Cookies' })

function cookie() {
  return document.cookie.split('; ').find((c) => c.startsWith(`${consentCookie}=`))?.split('=')[1] ?? null
}

function tagManagerScript() {
  return document.querySelector<HTMLScriptElement>(`script[src^="${tagManagerOrigin}"]`)
}

// Consent Mode commands pushed to Tag Manager's dataLayer, as arrays.
function consentCommands() {
  return (window.dataLayer ?? []).map((entry) => Array.from(entry as ArrayLike<unknown>)).filter((entry) => entry[0] === 'consent')
}

describe('Cookie consent', () => {
  beforeEach(() => {
    resetConsentForTests()
    resetTagManagerForTests()
  })
  afterEach(() => {
    resetConsentForTests()
    resetTagManagerForTests()
  })

  it('asks nothing when the app has no analytics', async () => {
    let asked = false
    server.use(
      http.get('*/api/consent/options', () => {
        asked = true
        return HttpResponse.json({ googleTagManagerId: null, version: 1 })
      }),
    )
    renderSite()

    await waitFor(() => expect(asked).toBe(true))
    await screen.findByText('Home')
    expect(screen.queryByRole('region', { name: 'Cookies' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cookie settings' })).not.toBeInTheDocument()
  })

  it('loads nothing until the visitor chooses', async () => {
    analyticsOn()
    renderSite()

    await banner()
    expect(tagManagerScript()).toBeNull()
    expect(window.dataLayer).toBeUndefined()
    expect(cookie()).toBeNull()
  })

  it('loads Tag Manager with everything granted when they accept all', async () => {
    analyticsOn()
    renderSite()

    await userEvent.click(within(await banner()).getByRole('button', { name: 'Accept all' }))

    expect(screen.queryByRole('region', { name: 'Cookies' })).not.toBeInTheDocument()
    expect(cookie()).toBe('1.1.1')
    expect(tagManagerScript()?.src).toBe(`${tagManagerOrigin}/gtm.js?id=GTM-TEST123`)
    expect(consentCommands()).toEqual([
      [
        'consent',
        'default',
        {
          analytics_storage: 'denied',
          ad_storage: 'denied',
          ad_user_data: 'denied',
          ad_personalization: 'denied',
          functionality_storage: 'granted',
          security_storage: 'granted',
        },
      ],
      ['consent', 'update', { analytics_storage: 'granted', ad_storage: 'granted', ad_user_data: 'granted', ad_personalization: 'granted' }],
    ])
  })

  it('loads nothing when they reject all, and lets them change their mind', async () => {
    analyticsOn()
    renderSite()

    await userEvent.click(within(await banner()).getByRole('button', { name: 'Reject all' }))

    expect(cookie()).toBe('1.0.0')
    expect(tagManagerScript()).toBeNull()
    expect(screen.queryByRole('region', { name: 'Cookies' })).not.toBeInTheDocument()

    // Later, from the footer: analytics only.
    await userEvent.click(screen.getByRole('button', { name: 'Cookie settings' }))
    const settings = await banner()
    expect(within(settings).getByRole('checkbox', { name: 'Necessary' })).toBeDisabled()
    expect(within(settings).getByRole('checkbox', { name: 'Analytics' })).not.toBeChecked()
    await userEvent.click(within(settings).getByRole('checkbox', { name: 'Analytics' }))
    await userEvent.click(within(settings).getByRole('button', { name: 'Save choices' }))

    expect(cookie()).toBe('1.1.0')
    expect(tagManagerScript()).not.toBeNull()
    expect(consentCommands().at(-1)).toEqual([
      'consent',
      'update',
      { analytics_storage: 'granted', ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' },
    ])
  })

  it('lets them choose each kind of cookie', async () => {
    analyticsOn()
    renderSite()

    await userEvent.click(within(await banner()).getByRole('button', { name: 'Choose' }))
    await userEvent.click(screen.getByRole('checkbox', { name: 'Marketing' }))
    await userEvent.click(screen.getByRole('button', { name: 'Save choices' }))

    expect(cookie()).toBe('1.0.1')
  })

  it('tells Tag Manager when they withdraw consent', async () => {
    analyticsOn()
    renderSite()
    await userEvent.click(within(await banner()).getByRole('button', { name: 'Accept all' }))

    await userEvent.click(screen.getByRole('button', { name: 'Cookie settings' }))
    const settings = await banner()
    await userEvent.click(within(settings).getByRole('checkbox', { name: 'Analytics' }))
    await userEvent.click(within(settings).getByRole('checkbox', { name: 'Marketing' }))
    await userEvent.click(within(settings).getByRole('button', { name: 'Save choices' }))

    expect(cookie()).toBe('1.0.0')
    expect(consentCommands().at(-1)).toEqual([
      'consent',
      'update',
      { analytics_storage: 'denied', ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' },
    ])
  })

  it("remembers a returning visitor's choice", async () => {
    document.cookie = `${consentCookie}=1.1.0; Path=/`
    resetTagManagerForTests()
    analyticsOn()
    renderSite()

    await waitFor(() => expect(tagManagerScript()).not.toBeNull())
    expect(screen.queryByRole('region', { name: 'Cookies' })).not.toBeInTheDocument()
  })

  it('asks again when the cookie policy has changed since they chose', async () => {
    document.cookie = `${consentCookie}=1.1.1; Path=/`
    analyticsOn(2)
    renderSite()

    await banner()
    expect(tagManagerScript()).toBeNull()
  })
})
