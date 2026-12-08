import { useId } from 'react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Section } from '../../components/Section'
import { LanguageSelect } from '../../components/LanguageSelect'
import { languages } from '@/lib/i18n'
import { ThemeSelect } from '../../components/ThemeSelect'
import { openConsentSettings, useConsent, type ConsentChoice } from '../consent/consent'
import { useConsentOptions } from '../consent/consentQueries'
import { LegalDocuments } from '../legal/LegalLinks'
import { useLegalOptions } from '../legal/legalQueries'
import { useAuthOptions } from '../auth/authQueries'
import { usePreferences, useSaveProductNews, useSaveTimeZone } from './accountQueries'
import { NativeSelect, NativeSelectOption } from '@/components/ui/native-select'
import { browserTimeZone, timeZones } from '@/lib/timeZone'
import { formatDate } from '@/lib/format'
import { Trans, useTranslation } from 'react-i18next'

// Settings: the theme, the cookie choice, product news and the accepted terms. The cookie choice and
// terms are also in the footer and the terms prompt; saving them to the account is
// PreferencesSync's job.
export function PreferencesSection() {
  const { t } = useTranslation()
  const languageId = useId()
  const themeId = useId()
  return (
    <Section title={t('preferences.title')} description={t('preferences.description')}>
      <div className="space-y-6">
        <div className="flex items-center gap-4">
          <label htmlFor={themeId} className="text-sm">
            {t('theme.label')}
          </label>
          <ThemeSelect id={themeId} size="default" />
        </div>
        {languages.length > 1 && (
          <div className="flex items-center gap-4">
            <label htmlFor={languageId} className="text-sm">
              {t('language.label')}
            </label>
            <LanguageSelect id={languageId} size="default" />
          </div>
        )}
        <TimeZonePreference />
        <CookiePreference />
        <ProductNewsPreference />
        <TermsPreference />
      </div>
    </Section>
  )
}

function consentKey(choice: ConsentChoice | null) {
  if (!choice) return 'preferences.consentNone'
  if (choice.analytics && choice.marketing) return 'preferences.consentAll'
  if (choice.analytics) return 'preferences.consentAnalytics'
  if (choice.marketing) return 'preferences.consentMarketing'
  return 'preferences.consentNecessary'
}

// Their time zone, for what depends on their day (daily limits, the times in emails). Saved from the
// browser until they choose one.
function TimeZonePreference() {
  const { t } = useTranslation()
  const id = useId()
  const preferences = usePreferences()
  const save = useSaveTimeZone()
  if (!preferences.data) return null
  const current = preferences.data.timeZone ?? browserTimeZone()
  const options = timeZones(current)
  if (options.length === 0) return null
  return (
    <div className="flex items-center gap-4">
      <label htmlFor={id} className="text-sm">
        {t('preferences.timeZone')}
      </label>
      <NativeSelect id={id} size="default" value={current ?? ''} onChange={(event) => save.mutate(event.target.value)}>
        {options.map((zone) => (
          <NativeSelectOption key={zone} value={zone}>
            {zone.replaceAll('_', ' ')}
          </NativeSelectOption>
        ))}
      </NativeSelect>
    </div>
  )
}

// Only when there's something to choose (Analytics:GoogleTagManagerId is set).
function CookiePreference() {
  const { t } = useTranslation()
  const options = useConsentOptions()
  const { choice } = useConsent(options.data?.version)
  if (!options.data?.googleTagManagerId) return null
  return (
    <div className="flex items-center justify-between gap-4">
      <p className="text-sm">
        <span className="block">{t('consent.title')}</span>
        <span className="text-muted-foreground">{t(consentKey(choice))}</span>
      </p>
      <Button variant="outline" type="button" onClick={openConsentSettings}>
        {t('consent.settings')}
      </Button>
    </div>
  )
}

// Only when the app asks (Accounts:AskForProductNews). Unticked unless they said yes.
function ProductNewsPreference() {
  const { t } = useTranslation()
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
          <span className="block">{t('preferences.productNews')}</span>
          <span className="text-muted-foreground">
            {t('preferences.productNewsText')} {choice && t('preferences.changedOn', { date: formatDate(choice.chosenAt) })}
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
  const { t } = useTranslation()
  const preferences = usePreferences()
  const accepted = preferences.data?.terms
  const documents = <LegalDocuments termsUrl={termsUrl} privacyUrl={privacyUrl} />
  return (
    <p className="text-sm">
      <span className="block">{t('legal.terms')}</span>
      <span className="text-muted-foreground">
        {accepted ? (
          <Trans i18nKey="preferences.accepted" values={{ date: formatDate(accepted.acceptedAt) }} components={{ documents }} />
        ) : (
          <Trans i18nKey="preferences.see" components={{ documents }} />
        )}
      </span>
    </p>
  )
}
