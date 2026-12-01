import { useState, type FormEvent } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { api } from '../../lib/api/client'
import { setTokens } from '../../lib/api/authTokens'
import { problemMessage } from '../../lib/api/problemDetails'
import { FormField } from '../../components/FormField'

// The second step of signing in with two-factor authentication on, after the password or Google
// and GitHub: a code from the authenticator app, or a recovery code, with the ticket the first
// step gave. onRestart: back to the first step, when the ticket has expired.
export function TwoFactorForm({ ticket, onSuccess, onRestart }: { ticket: string; onSuccess: () => void; onRestart: () => void }) {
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
      setError(useRecoveryCode ? "That recovery code didn't work, or it's been used." : "That code didn't work. Try the newest code from your app.")
      return
    }

    setExpired((problem as { reason?: string } | undefined)?.reason === 'TwoFactorExpired')
    setError(problemMessage(problem, "That code didn't work."))
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-3">
      <p className="text-sm text-muted-foreground">
        {useRecoveryCode
          ? 'Enter one of the recovery codes you saved when you set up two-factor authentication. Each works once.'
          : 'Enter the 6-digit code from your authenticator app.'}
      </p>
      <FormField label={useRecoveryCode ? 'Recovery code' : 'Authentication code'}>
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
          Log in again
        </Button>
      ) : (
        <Button type="submit" disabled={submitting}>
          {submitting ? 'Checking…' : 'Continue'}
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
        {useRecoveryCode ? 'Use a code from your app instead' : 'Use a recovery code instead'}
      </Button>
    </form>
  )
}
