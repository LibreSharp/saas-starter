import { useId, useState } from 'react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { LegalDocuments } from '../legal/LegalLinks'
import { useLegalOptions } from '../legal/legalQueries'
import { useAuth } from './useAuth'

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

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault()
    if (legal?.enabled && !accepted) {
      setError(`Accept the ${legal.termsUrl && legal.privacyUrl ? 'terms of service and privacy policy' : legal.termsUrl ? 'terms of service' : 'privacy policy'} to create an account.`)
      return
    }
    setSubmitting(true)
    setError(null)

    const result = await register(email, password, legal?.enabled ? legal.version : undefined)
    setSubmitting(false)

    if (!result.ok) {
      setError(result.error)
      return
    }

    onSuccess?.(email)
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-3">
      <Input
        type="email"
        required
        aria-label="Email"
        placeholder="Email"
        autoComplete="email"
        value={email}
        onChange={(event) => setEmail(event.target.value)}
      />
      <Input
        type="password"
        required
        aria-label="Password"
        placeholder="Password"
        autoComplete="new-password"
        value={password}
        onChange={(event) => setPassword(event.target.value)}
      />

      {legal?.enabled && (
        <div className="flex items-start gap-2 text-sm">
          <Checkbox id={acceptId} checked={accepted} onCheckedChange={(value) => setAccepted(value === true)} className="mt-0.5" />
          <label htmlFor={acceptId}>
            I agree to <LegalDocuments termsUrl={legal.termsUrl} privacyUrl={legal.privacyUrl} />
          </label>
        </div>
      )}

      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}

      <Button type="submit" disabled={submitting}>
        {submitting ? 'Creating account…' : 'Create account'}
      </Button>
    </form>
  )
}
