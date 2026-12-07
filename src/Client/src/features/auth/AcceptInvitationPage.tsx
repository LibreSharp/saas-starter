import { useState, type FormEvent } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { api } from '../../lib/api/client'
import { setTokens } from '../../lib/api/authTokens'
import { problemMessage } from '../../lib/api/problemDetails'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { AuthCard } from './AuthCard'
import { FormField } from '../../components/FormField'
import { useTranslation } from 'react-i18next'

// Opened from the invitation email an admin sent: /accept-invitation?userId=...&email=...&token=...
// Choosing a password finishes the account and signs the person in.
export function AcceptInvitationPage() {
  const { t } = useTranslation()
  const [params] = useSearchParams()
  const userId = params.get('userId') ?? ''
  const email = params.get('email') ?? ''
  const token = params.get('token') ?? ''
  const navigate = useNavigate()
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const mismatch = confirmPassword.length > 0 && confirmPassword !== password

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (mismatch) return
    setSubmitting(true)
    setError(null)
    const { data, error } = await api.POST('/api/auth/accept-invitation', { body: { userId, token, password } })
    setSubmitting(false)
    if (!data) {
      setError(problemMessage(error, t('auth.invitationFailed')))
      return
    }
    setTokens(data)
    navigate('/todos', { replace: true })
  }

  if (!userId || !token) {
    return (
      <AuthCard title={t('auth.invitationTitle')}>
        <p role="alert" className="text-sm text-destructive">{t('auth.invitationIncomplete')}</p>
      </AuthCard>
    )
  }

  return (
    <AuthCard title={t('auth.invitationTitle')}>
      <form onSubmit={submit} className="flex flex-col gap-3">
        {email && <p className="text-sm text-muted-foreground">{t('auth.choosePasswordFor', { email })}</p>}
        <FormField label={t('auth.password')}>
          <Input
            type="password"
            required
            autoComplete="new-password"
            minLength={8}
            value={password}
            onChange={(event) => setPassword(event.target.value)}
          />
        </FormField>
        <FormField label={t('auth.confirmPassword')}>
          <Input
            type="password"
            required
            autoComplete="new-password"
            minLength={8}
            value={confirmPassword}
            onChange={(event) => setConfirmPassword(event.target.value)}
          />
        </FormField>
        {mismatch && <p role="alert" className="text-sm text-destructive">{t('auth.passwordsDontMatch')}</p>}
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
        <Button type="submit" disabled={submitting || mismatch}>
          {t('auth.createMyAccount')}
        </Button>
      </form>
    </AuthCard>
  )
}
