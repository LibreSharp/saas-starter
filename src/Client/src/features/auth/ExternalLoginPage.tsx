import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { signInWithCookie } from '../../lib/api/client'
import { AuthCard } from './AuthCard'
import { TwoFactorForm } from './TwoFactorForm'
import { useTranslation } from 'react-i18next'

// Where the API sends the browser back after signing in with Google or GitHub:
// /external-login#signedIn=true or /external-login#error=..., or #twoFactorTicket=... when the
// account has two-factor authentication on, to ask for a code.
// Signed in, the refresh token is already in its HttpOnly cookie. Nothing in the URL can sign
// anyone in, so a link from someone else can't put a visitor in their account. A ref makes sure
// the cookie is used once, even when React runs effects twice in development.
export function ExternalLoginPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  // Read the fragment during the first render (not in the effect, which clears it).
  const [fragment] = useState(() => new URLSearchParams(window.location.hash.slice(1)))
  const signedIn = fragment.has('signedIn')
  const twoFactorTicket = fragment.get('twoFactorTicket')
  const [error, setError] = useState<string | null>(() =>
    signedIn || twoFactorTicket ? null : (fragment.get('error') ?? t('auth.signInFailed')),
  )
  const started = useRef(false)

  useEffect(() => {
    if (started.current) return
    started.current = true
    // Take the ticket or message out of the address bar and browser history.
    window.history.replaceState(null, '', window.location.pathname)
    if (!signedIn) return

    void signInWithCookie().then((ok) => {
      if (!ok) {
        setError(t('auth.signInFailed'))
        return
      }
      navigate('/todos', { replace: true })
    })
  }, [navigate, signedIn, t])

  if (twoFactorTicket) {
    return (
      <AuthCard title={t('auth.twoFactorTitle')}>
        <TwoFactorForm
          ticket={twoFactorTicket}
          onSuccess={() => navigate('/todos', { replace: true })}
          onRestart={() => navigate('/login', { replace: true })}
        />
      </AuthCard>
    )
  }

  return (
    <AuthCard title={t('auth.signingIn')}>
      {error ? (
        <>
          <p role="alert" className="text-sm text-destructive">{error}</p>
          <Link to="/login" className="text-sm text-primary underline underline-offset-4">{t('auth.backToLogIn')}</Link>
        </>
      ) : (
        <p className="text-muted-foreground">{t('auth.oneMoment')}</p>
      )}
    </AuthCard>
  )
}
