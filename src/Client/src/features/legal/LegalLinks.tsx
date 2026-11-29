import type { ReactNode } from 'react'
import { useLegalOptions } from './legalQueries'

// Links to the terms and privacy policy (Legal settings on the server), when they're set. Plain
// links, since either may be a page outside the app.
export function LegalLinks() {
  const options = useLegalOptions()
  if (!options.data?.enabled) return null
  return (
    <>
      {options.data.termsUrl && <LegalLink href={options.data.termsUrl}>Terms</LegalLink>}
      {options.data.privacyUrl && <LegalLink href={options.data.privacyUrl}>Privacy</LegalLink>}
    </>
  )
}

export function LegalLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <a href={href} className="underline-offset-4 hover:underline" target="_blank" rel="noreferrer">
      {children}
    </a>
  )
}

// "the terms of service and privacy policy", with links, for sentences asking people to accept
// them.
export function LegalDocuments({ termsUrl, privacyUrl }: { termsUrl: string | null; privacyUrl: string | null }) {
  const terms = termsUrl && (
    <a href={termsUrl} className="underline underline-offset-4" target="_blank" rel="noreferrer">
      terms of service
    </a>
  )
  const privacy = privacyUrl && (
    <a href={privacyUrl} className="underline underline-offset-4" target="_blank" rel="noreferrer">
      privacy policy
    </a>
  )
  return terms && privacy ? (
    <>
      the {terms} and {privacy}
    </>
  ) : (
    <>the {terms || privacy}</>
  )
}
