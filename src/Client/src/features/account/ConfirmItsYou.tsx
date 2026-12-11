import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { Input } from '@/components/ui/input'

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="block text-sm">
      <span className="mb-1 block text-muted-foreground">{label}</span>
      {children}
    </label>
  )
}

// What changing the email, ending sessions or deleting the account asks for, so a stolen session
// alone can't: the password if the account has one, and a code if two-factor authentication is on
// (the API's TwoFactor.ConfirmItsYouAsync).
export function ConfirmItsYou({
  hasPassword,
  twoFactorEnabled,
  password,
  code,
  onPassword,
  onCode,
}: {
  hasPassword: boolean
  twoFactorEnabled: boolean
  password: string
  code: string
  onPassword: (value: string) => void
  onCode: (value: string) => void
}) {
  const { t } = useTranslation()
  return (
    <>
      {hasPassword && (
        <Field label={t('settings.confirmPassword')}>
          <Input type="password" required autoComplete="current-password" value={password} onChange={(e) => onPassword(e.target.value)} />
        </Field>
      )}
      {twoFactorEnabled && (
        <Field label={t('settings.confirmCode')}>
          <Input required autoComplete="one-time-code" value={code} onChange={(e) => onCode(e.target.value)} />
        </Field>
      )}
    </>
  )
}
