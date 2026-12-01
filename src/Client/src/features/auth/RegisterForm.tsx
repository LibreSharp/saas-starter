import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { LegalDocuments } from '../legal/LegalLinks'
import { useLegalOptions } from '../legal/legalQueries'
import { useAuthOptions } from './authQueries'
import { useAuth } from './useAuth'
import { FormField } from '../../components/FormField'

export function RegisterForm({ onSuccess }: { onSuccess?: (email: string) => void }) {
  const { register } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  // When the app has terms and a privacy policy, signing up means accepting them (the API
  // records which version, and when).
  const legal = useLegalOptions().data
  const [accepted, setAccepted] = useState(false)
  const acceptId = useId()
  // An unticked box, separate from the terms (Accounts:AskForProductNews).
  const askForNews = useAuthOptions().data?.productNews ?? false
  const [productNews, setProductNews] = useState(false)
  const newsId = useId()

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault()
    if (legal?.enabled && !accepted) {
      setError(`Accept the ${legal.termsUrl && legal.privacyUrl ? 'terms of service and privacy policy' : legal.termsUrl ? 'terms of service' : 'privacy policy'} to create an account.`)
      return
    }
    setSubmitting(true)
    setError(null)

    const result = await register(email, password, {
      acceptedTermsVersion: legal?.enabled ? legal.version : undefined,
      productNews: askForNews ? productNews : undefined,
    })
    setSubmitting(false)

    if (!result.ok) {
      setError(result.error)
      return
    }

    onSuccess?.(email)
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-3">
      <FormField label="Email">
        <Input
          type="email"
          required
          autoComplete="email"
          value={email}
          onChange={(event) => setEmail(event.target.value)}
        />
      </FormField>
      <FormField label="Password">
        <Input
          type="password"
          required
          autoComplete="new-password"
          minLength={8}
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />
      </FormField>

      {legal?.enabled && (
        <div className="flex items-start gap-2 text-sm">
          <Checkbox id={acceptId} checked={accepted} onCheckedChange={(value) => setAccepted(value === true)} className="mt-0.5" />
          <label htmlFor={acceptId}>
            I agree to <LegalDocuments termsUrl={legal.termsUrl} privacyUrl={legal.privacyUrl} />
          </label>
        </div>
      )}

      {askForNews && (
        <div className="flex items-start gap-2 text-sm">
          <Checkbox id={newsId} checked={productNews} onCheckedChange={(value) => setProductNews(value === true)} className="mt-0.5" />
          <label htmlFor={newsId}>Send me product news (you can change this in Settings)</label>
        </div>
      )}

      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}

      <Button type="submit" disabled={submitting}>
        {submitting ? 'Creating account…' : 'Create account'}
      </Button>
    </form>
  )
}
