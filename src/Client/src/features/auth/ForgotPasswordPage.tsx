import { useState, type FormEvent } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { api } from '../../lib/api/client'
import { problemMessage } from '../../lib/api/problemDetails'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { AuthCard } from './AuthCard'
import { FormField } from '../../components/FormField'

export function ForgotPasswordPage() {
  const { t } = useTranslation()
  const [email, setEmail] = useState('')
  const [sent, setSent] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setSubmitting(true)
    setError(null)
    const { error, response } = await api.POST('/api/auth/forgot-password', { body: { email } })
    setSubmitting(false)
    if (!response.ok) {
      setError(problemMessage(error, t('auth.somethingWrong')))
      return
    }
    setSent(true)
  }

  return (
    <AuthCard title={t('auth.resetTitle')}>
      {sent ? (
        // The API answers the same whether or not the email has an account.
        <p role="status" className="text-sm text-muted-foreground">
          <Trans i18nKey="auth.resetSent" values={{ email }} components={{ strong: <strong /> }} />
        </p>
      ) : (
        <form onSubmit={submit} className="flex flex-col gap-3">
          <p className="text-sm text-muted-foreground">{t('auth.resetIntro')}</p>
          <FormField label={t('auth.email')}>
            <Input
              type="email"
              required
              value={email}
              onChange={(event) => setEmail(event.target.value)}
            />
          </FormField>
          {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
          <Button type="submit" disabled={submitting}>
            {t('auth.sendResetLink')}
          </Button>
        </form>
      )}
      <Link to="/login" className="text-center text-sm text-primary underline underline-offset-4">
        {t('auth.backToLogIn')}
      </Link>
    </AuthCard>
  )
}
