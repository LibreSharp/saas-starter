import type { ConsentChoice } from './consent'

// Google Tag Manager, loaded only once the visitor accepts analytics or marketing cookies, so
// nothing reaches Google before they choose. Its tags (Google Analytics, Datadog, Rollbar...) are
// set up in Tag Manager, not here (docs/analytics.md). Each choice is passed on with Google's
// Consent Mode, which Google's own tags follow; other tags need a consent trigger in Tag Manager.

declare global {
  interface Window {
    dataLayer?: unknown[]
  }
}

export const tagManagerOrigin = 'https://www.googletagmanager.com'

let loaded = false

// Tag Manager reads Consent Mode commands as `arguments` objects, as Google's gtag snippet pushes
// them; plain arrays are ignored.
function gtag(..._command: unknown[]) {
  ;(window.dataLayer ??= []).push(arguments)
}

function granted(on: boolean) {
  return on ? 'granted' : 'denied'
}

function consentMode(choice: ConsentChoice) {
  return {
    analytics_storage: granted(choice.analytics),
    ad_storage: granted(choice.marketing),
    ad_user_data: granted(choice.marketing),
    ad_personalization: granted(choice.marketing),
  }
}

export function applyConsent(containerId: string, choice: ConsentChoice) {
  if (loaded) {
    // Already on the page: its tags stop using cookies the visitor has now refused. (Cookies
    // they set earlier stay until they expire; Google's tags don't read them while refused.)
    gtag('consent', 'update', consentMode(choice))
    return
  }
  if (!choice.analytics && !choice.marketing) return

  gtag('consent', 'default', {
    ...consentMode({ analytics: false, marketing: false }),
    functionality_storage: 'granted',
    security_storage: 'granted',
  })
  gtag('consent', 'update', consentMode(choice))
  window.dataLayer!.push({ 'gtm.start': Date.now(), event: 'gtm.js' })

  const script = document.createElement('script')
  script.async = true
  script.src = `${tagManagerOrigin}/gtm.js?id=${encodeURIComponent(containerId)}`
  document.head.appendChild(script)
  loaded = true
}

// For tests: as if the page had just loaded.
export function resetTagManagerForTests() {
  loaded = false
  delete window.dataLayer
  document.querySelectorAll(`script[src^="${tagManagerOrigin}"]`).forEach((script) => script.remove())
}
