import { useId } from 'react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Section } from '../../components/Section'
import { ThemeSelect } from '../../components/ThemeSelect'
import { openConsentSettings, useConsent, type ConsentChoice } from '../consent/consent'
import { useConsentOptions } from '../consent/consentQueries'
import { LegalDocuments } from '../legal/LegalLinks'
import { useLegalOptions } from '../legal/legalQueries'
import { useAuthOptions } from '../auth/authQueries'
import { usePreferences, useSaveProductNews } from './accountQueries'
import { formatDate } from '@/lib/format'

// Settings: the theme, the cookie choice, product news and the accepted terms. The cookie choice and
// terms are also in the footer and the terms prompt; saving them to the account is
// PreferencesSync's job.
export function PreferencesSection() {
  const themeId = useId()
  return (
    <Section title="Preferences" description="The theme, cookies, product news, and the terms you accepted.">
      <div className="space-y-6">
        <div className="flex items-center gap-4">
          <label htmlFor={themeId} className="text-sm">
            Theme
          </label>
          <ThemeSelect id={themeId} size="default" />
        </div>
        <CookiePreference />
        <ProductNewsPreference />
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

// Only when the app asks (Accounts:AskForProductNews). Unticked unless they said yes.
function ProductNewsPreference() {
  const id = useId()
  const options = useAuthOptions()
  const preferences = usePreferences()
  const save = useSaveProductNews()
  if (!options.data?.productNews || !preferences.data) return null
  const choice = preferences.data.productNews
  return (
    <div className="text-sm">
      <div className="flex items-start gap-2">
        <Checkbox
          id={id}
          className="mt-0.5"
          checked={choice?.subscribed ?? false}
          disabled={save.isPending}
          onCheckedChange={(value) => save.mutate(value === true)}
        />
        <label htmlFor={id}>
          <span className="block">Send me product news</span>
          <span className="text-muted-foreground">
            New features and offers, by email. {choice && `Changed on ${formatDate(choice.chosenAt)}.`}
          </span>
        </label>
      </div>
      {save.error && <p role="alert" className="mt-2 text-destructive">{save.error.message}</p>}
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
            You accepted {documents} on {formatDate(accepted.acceptedAt)}.
          </>
        ) : (
          <>See {documents}.</>
        )}
      </span>
    </p>
  )
}
