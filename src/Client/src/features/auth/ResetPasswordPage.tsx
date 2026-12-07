import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { api } from '../../lib/api/client'
import { problemMessage } from '../../lib/api/problemDetails'
import type { AuthLocationState } from './routeGuards'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { AuthCard } from './AuthCard'
import { FormField } from '../../components/FormField'
import { useTranslation } from 'react-i18next'

// Opened from the link in the password reset email: /reset-password?email=...&token=...
export function ResetPasswordPage() {
  const { t } = useTranslation()
  const [params] = useSearchParams()
  const email = params.get('email') ?? ''
  const token = params.get('token') ?? ''
  const navigate = useNavigate()
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const mismatch = confirmPassword.length > 0 && confirmPassword !== newPassword

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (mismatch) return
    setSubmitting(true)
    setError(null)
    const { error, response } = await api.POST('/api/auth/reset-password', { body: { email, token, newPassword } })
    setSubmitting(false)
    if (!response.ok) {
      setError(problemMessage(error, t('auth.resetFailed')))
      return
    }
    navigate('/login', {
      replace: true,
      state: { notice: t('auth.resetDone') } satisfies AuthLocationState,
    })
  }

  if (!email || !token) {
    return (
      <AuthCard title={t('auth.resetTitle')}>
        <p role="alert" className="text-sm text-destructive">{t('auth.resetIncomplete')}</p>
        <Link to="/forgot-password" className="text-sm text-primary underline underline-offset-4">{t('auth.requestNewLink')}</Link>
      </AuthCard>
    )
  }

  return (
    <AuthCard title={t('auth.chooseNewPassword')}>
      <form onSubmit={submit} className="flex flex-col gap-3">
        <p className="text-sm text-muted-foreground">{t('auth.forEmail', { email })}</p>
        <FormField label={t('auth.newPassword')}>
          <Input
            type="password"
            required
            autoComplete="new-password"
            minLength={8}
            value={newPassword}
            onChange={(event) => setNewPassword(event.target.value)}
          />
        </FormField>
        <FormField label={t('auth.confirmNewPassword')}>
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
          {t('auth.setNewPassword')}
        </Button>
        {error && (
          <Link to="/forgot-password" className="text-center text-sm text-primary underline underline-offset-4">
            {t('auth.requestNewLink')}
          </Link>
        )}
      </form>
    </AuthCard>
  )
}
