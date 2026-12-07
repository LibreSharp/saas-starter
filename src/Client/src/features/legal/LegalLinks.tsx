import type { ReactNode } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { useLegalOptions } from './legalQueries'

// Links to the terms and privacy policy (Legal settings on the server), when they're set. Plain
// links, since either may be a page outside the app.
export function LegalLinks() {
  const { t } = useTranslation()
  const options = useLegalOptions()
  if (!options.data?.enabled) return null
  return (
    <>
      {options.data.termsUrl && <LegalLink href={options.data.termsUrl}>{t('legal.terms')}</LegalLink>}
      {options.data.privacyUrl && <LegalLink href={options.data.privacyUrl}>{t('legal.privacy')}</LegalLink>}
    </>
  )
}

export function LegalLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a href={href} className="underline underline-offset-4" target="_blank" rel="noreferrer">
      {children}
    </a>
  )
}

// "the terms of service and privacy policy", with links, for sentences asking people to accept
// them.
export function LegalDocuments({ termsUrl, privacyUrl }: { termsUrl: string | null; privacyUrl: string | null }) {
  const link = <a href={termsUrl ?? undefined} className="underline underline-offset-4" target="_blank" rel="noreferrer" />
  const components = {
    terms: link,
    privacy: <a href={privacyUrl ?? undefined} className="underline underline-offset-4" target="_blank" rel="noreferrer" />,
  }
  const i18nKey = termsUrl && privacyUrl ? 'legal.documentsBoth' : termsUrl ? 'legal.documentsTerms' : 'legal.documentsPrivacy'
  return <Trans i18nKey={i18nKey} components={components} />
}
