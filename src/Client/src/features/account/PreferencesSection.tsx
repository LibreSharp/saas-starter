import { useId } from 'react'
import { Button } from '@/components/ui/button'
import { Section } from '../../components/Section'
import { ThemeSelect } from '../../components/ThemeSelect'
import { openConsentSettings, useConsent, type ConsentChoice } from '../consent/consent'
import { useConsentOptions } from '../consent/consentQueries'
import { LegalDocuments } from '../legal/LegalLinks'
import { useLegalOptions } from '../legal/legalQueries'
import { usePreferences } from './accountQueries'

// Settings: the theme, the cookie choice and the accepted terms, which are also in the footer and
// the terms prompt. Saving them to the account is PreferencesSync's job.
export function PreferencesSection() {
  const themeId = useId()
  return (
    <Section title="Preferences">
      <div className="space-y-6">
        <div className="flex items-center justify-between gap-4">
          <label htmlFor={themeId} className="text-sm">
            Theme
          </label>
          <div className="w-40">
            <ThemeSelect id={themeId} size="default" />
          </div>
        </div>
        <CookiePreference />
        <TermsPreference />
      </div>
    </Section>
  )
}

function describeConsent(choice: ConsentChoice | null) {
  if (!choice) return "You haven't chosen which cookies to accept yet."
  if (choice.analytics && choice.marketing) return 'You accept analytics and marketing cookies.'
  if (choice.analytics) return 'You accept analytics cookies, but not marketing cookies.'
  if (choice.marketing) return 'You accept marketing cookies, but not analytics cookies.'
  return 'You accept only the cookies this app needs to work.'
}

// Only when there's something to choose (Analytics:GoogleTagManagerId is set).
function CookiePreference() {
  const options = useConsentOptions()
  const { choice } = useConsent(options.data?.version)
  if (!options.data?.googleTagManagerId) return null
  return (
    <div className="flex items-center justify-between gap-4">
      <p className="text-sm">
        <span className="block">Cookies</span>
        <span className="text-muted-foreground">{describeConsent(choice)}</span>
      </p>
      <Button variant="outline" type="button" onClick={openConsentSettings}>
        Cookie settings
      </Button>
    </div>
  )
}

// Only when there are terms to accept (Legal settings). TermsGate asks for anything newer.
function TermsPreference() {
  const legal = useLegalOptions()
  if (!legal.data?.enabled) return null
  return <AcceptedTerms termsUrl={legal.data.termsUrl} privacyUrl={legal.data.privacyUrl} />
}

function AcceptedTerms({ termsUrl, privacyUrl }: { termsUrl: string | null; privacyUrl: string | null }) {
  const preferences = usePreferences()
  const accepted = preferences.data?.terms
  const documents = <LegalDocuments termsUrl={termsUrl} privacyUrl={privacyUrl} />
  return (
    <p className="text-sm">
      <span className="block">Terms</span>
      <span className="text-muted-foreground">
        {accepted ? (
          <>
            You accepted {documents} on {new Date(accepted.acceptedAt).toLocaleDateString()}.
          </>
        ) : (
          <>See {documents}.</>
        )}
      </span>
    </p>
  )
}
