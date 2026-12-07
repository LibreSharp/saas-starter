import { useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { api } from '../../lib/api/client'
import { setTokens } from '../../lib/api/authTokens'
import { isCancelled, loginWithPasskey, passkeysSupported } from '../../lib/passkeys'
import { TwoFactorForm } from './TwoFactorForm'
import { useAuth, type LoginRefusal } from './useAuth'
import { SuccessText } from '../../components/Messages'
import { FormField } from '../../components/FormField'

// The demo login the API creates in Development (see .env.development). Both values are
// undefined in a production build, so nothing is pre-filled there.
const devEmail: string = import.meta.env.DEV ? (import.meta.env.VITE_DEV_LOGIN_EMAIL ?? '') : ''
const devPassword: string = import.meta.env.DEV ? (import.meta.env.VITE_DEV_LOGIN_PASSWORD ?? '') : ''

export function LoginForm({ onSuccess }: { onSuccess?: () => void }) {
  const { t } = useTranslation()
  const { login } = useAuth()
  const [email, setEmail] = useState(devEmail)
  const [password, setPassword] = useState(devPassword)
  const [error, setError] = useState<string | null>(null)
  const [refusal, setRefusal] = useState<LoginRefusal | null>(null)
  const [resent, setResent] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  // Set when the password was right and two-factor authentication asks for a code next.
  const [twoFactorTicket, setTwoFactorTicket] = useState<string | null>(null)

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault()
    setSubmitting(true)
    setError(null)
    setRefusal(null)
    setResent(false)

    const result = await login(email, password)
    setSubmitting(false)

    if (!result.ok) {
      if (result.reason === 'TwoFactorRequired' && result.twoFactorTicket) {
        setTwoFactorTicket(result.twoFactorTicket)
        return
      }
      setError(result.error)
      setRefusal(result.reason ?? null)
      return
    }

    onSuccess?.()
  }

  async function handlePasskey() {
    setError(null)
    setRefusal(null)
    try {
      setTokens(await loginWithPasskey())
      onSuccess?.()
    } catch (e) {
      if (!isCancelled(e)) setError(e instanceof Error ? e.message : t('auth.passkeyFailed'))
    }
  }

  if (twoFactorTicket) {
    return (
      <TwoFactorForm
        ticket={twoFactorTicket}
        onSuccess={() => onSuccess?.()}
        onRestart={() => {
          setTwoFactorTicket(null)
          setPassword('')
        }}
      />
    )
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-3">
      {devEmail && (
        <p className="text-sm text-muted-foreground">
          <Trans i18nKey="auth.devPrefilled" values={{ email: devEmail }} components={{ strong: <strong /> }} />
        </p>
      )}

      <FormField label={t('auth.email')}>
        <Input
          type="email"
          required
          autoComplete="email"
          value={email}
          onChange={(event) => setEmail(event.target.value)}
        />
      </FormField>
      <FormField label={t('auth.password')}>
        <Input
          type="password"
          required
          autoComplete="current-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />
      </FormField>

      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      {refusal === 'LockedOut' && (
        <Link to="/forgot-password" className="text-sm text-primary underline underline-offset-4">
          {t('auth.resetTitle')}
        </Link>
      )}
      {refusal === 'EmailNotConfirmed' &&
        (resent ? (
          <SuccessText>{t('auth.confirmationResent', { email })}</SuccessText>
        ) : (
          <Button
            type="button"
            variant="link"
            className="h-auto justify-start px-0"
            onClick={async () => {
              await api.POST('/api/auth/resend-confirmation', { body: { email } })
              setResent(true)
            }}
          >
            {t('auth.resendConfirmation')}
          </Button>
        ))}

      <Button type="submit" disabled={submitting}>
        {submitting ? t('auth.loggingIn') : t('auth.logIn')}
      </Button>

      {passkeysSupported() && (
        <Button type="button" variant="outline" onClick={handlePasskey}>
          {t('auth.logInWithPasskey')}
        </Button>
      )}
    </form>
  )
}
