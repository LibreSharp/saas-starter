import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { api } from '../../lib/api/client'
import { setTokens } from '../../lib/api/authTokens'
import { AuthCard } from './AuthCard'
import { TwoFactorForm } from './TwoFactorForm'
import { useTranslation } from 'react-i18next'

// Where the API sends the browser back after signing in with Google or GitHub:
// /external-login#refreshToken=... or /external-login#error=..., or #twoFactorTicket=... when the
// account has two-factor authentication on, to ask for a code.
// The refresh token is swapped straight away for new tokens, which also makes the one in the URL
// useless (refresh tokens rotate). A ref makes sure that happens once, even when React runs
// effects twice in development.
export function ExternalLoginPage() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  // Read the fragment during the first render (not in the effect, which clears it).
  const [fragment] = useState(() => new URLSearchParams(window.location.hash.slice(1)))
  const refreshToken = fragment.get('refreshToken')
  const twoFactorTicket = fragment.get('twoFactorTicket')
  const [error, setError] = useState<string | null>(() =>
    refreshToken || twoFactorTicket ? null : (fragment.get('error') ?? t('auth.signInFailed')),
  )
  const started = useRef(false)

  useEffect(() => {
    if (started.current) return
    started.current = true
    // Take the token out of the address bar and browser history.
    window.history.replaceState(null, '', window.location.pathname)
    if (!refreshToken) return

    void api.POST('/api/auth/refresh', { body: { refreshToken } }).then(({ data }) => {
      if (!data) {
        setError(t('auth.signInFailed'))
        return
      }
      setTokens(data)
      navigate('/todos', { replace: true })
    })
  }, [navigate, refreshToken, t])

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
