import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { api } from '../../lib/api/client'
import { setTokens } from '../../lib/api/authTokens'
import { problemMessage } from '../../lib/api/problemDetails'
import { FormField } from '../../components/FormField'
import { useTranslation } from 'react-i18next'

// The second step of signing in with two-factor authentication on, after the password or Google
// and GitHub: a code from the authenticator app, or a recovery code, with the ticket the first
// step gave. onRestart: back to the first step, when the ticket has expired.
export function TwoFactorForm({ ticket, onSuccess, onRestart }: { ticket: string; onSuccess: () => void; onRestart: () => void }) {
  const { t } = useTranslation()
  const [code, setCode] = useState('')
  const [useRecoveryCode, setUseRecoveryCode] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [expired, setExpired] = useState(false)
  const [submitting, setSubmitting] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setSubmitting(true)
    setError(null)
    const { data, error: problem, response } = await api.POST('/api/auth/two-factor', { body: { ticket, code } })
    setSubmitting(false)
    if (data) {
      setTokens(data)
      onSuccess()
      return
    }

    if (response.status === 401) {
      setError(t(useRecoveryCode ? 'auth.recoveryCodeFailed' : 'auth.codeFailed'))
      return
    }

    setExpired((problem as { reason?: string } | undefined)?.reason === 'TwoFactorExpired')
    setError(problemMessage(problem, t('auth.codeFailedShort')))
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-3">
      <p className="text-sm text-muted-foreground">
        {useRecoveryCode
          ? t('auth.recoveryCodeIntro')
          : t('auth.codeIntro')}
      </p>
      <FormField label={useRecoveryCode ? t('auth.recoveryCode') : t('auth.authCode')}>
        <Input
          required
          autoFocus
          placeholder={useRecoveryCode ? 'XXXXX-XXXXX-XXXXX-XXXXX-XXXXX' : '123456'}
          autoComplete="one-time-code"
          inputMode={useRecoveryCode ? 'text' : 'numeric'}
          maxLength={40}
          value={code}
          onChange={(event) => setCode(event.target.value)}
        />
      </FormField>

      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}

      {expired ? (
        <Button type="button" onClick={onRestart}>
          {t('auth.logInAgain')}
        </Button>
      ) : (
        <Button type="submit" disabled={submitting}>
          {submitting ? t('auth.checking') : t('auth.continue')}
        </Button>
      )}

      <Button
        type="button"
        variant="link"
        className="h-auto justify-start px-0"
        onClick={() => {
          setUseRecoveryCode(!useRecoveryCode)
          setCode('')
          setError(null)
        }}
      >
        {useRecoveryCode ? t('auth.useAppCode') : t('auth.useRecoveryCode')}
      </Button>
    </form>
  )
}
