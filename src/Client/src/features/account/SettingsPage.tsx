import { useEffect, useState, type FormEvent, type ReactNode } from 'react'
import { useAuthOptions } from '../auth/authQueries'
import { isCancelled, passkeysSupported } from '../../lib/passkeys'
import { useNavigate } from 'react-router'
import { setTokens } from '../../lib/api/authTokens'
import type { HomeLocationState } from '../../components/HomePage'
import {
  startLinkingExternalLogin,
  useChangePassword,
  useDeleteAccount,
  useAddPasskey,
  useExternalLogins,
  useMe,
  usePasskeys,
  useRemoveExternalLogin,
  useRemovePasskey,
  useRemovePicture,
  useRenamePasskey,
  useUpdateProfile,
  useUploadPicture,
} from './accountQueries'
import { PicturePicker } from './PicturePicker'
import { PreferencesSection } from './PreferencesSection'
import { SessionsSection } from './SessionsSection'
import { TwoFactorSection } from './TwoFactorSection'
import { UserAvatar } from './UserAvatar'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Section } from '../../components/Section'
import { DownloadDataSection } from '../notifications/DownloadDataSection'
import { EmailPreferencesSection } from '../notifications/EmailPreferencesSection'
import { Reveal, RevealActions } from '../../components/Reveal'
import { SuccessText } from '../../components/Messages'
import { formatDate } from '@/lib/format'
import { useTranslation } from 'react-i18next'

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="block text-sm">
      <span className="mb-1 block text-muted-foreground">{label}</span>
      {children}
    </label>
  )
}

function Result({ error, success }: { error: Error | null; success?: string | false }) {
  if (error) return <p role="alert" className="text-sm text-destructive">{error.message}</p>
  if (success) return <SuccessText>{success}</SuccessText>
  return null
}

// What changing the email or deleting the account asks for, so a stolen session alone can't: the
// password if the account has one, and a code if two-factor authentication is on (the API's
// TwoFactor.ConfirmItsYouAsync).
function ConfirmItsYou({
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

function ProfileSection() {
  const { t } = useTranslation()
  const me = useMe()
  const update = useUpdateProfile()
  const uploadPicture = useUploadPicture()
  const removePicture = useRemovePicture()
  const options = useAuthOptions()
  const [email, setEmail] = useState<string | null>(null)
  const [displayName, setDisplayName] = useState<string | null>(null)
  const [currentPassword, setCurrentPassword] = useState('')
  const [twoFactorCode, setTwoFactorCode] = useState('')

  if (me.isPending) return <Section title={t('settings.profile')}><p className="text-muted-foreground">{t('common.loading')}</p></Section>
  if (me.isError) return <Section title={t('settings.profile')}><Result error={me.error} /></Section>

  // Show what the user typed, or the saved values until they type.
  const emailValue = email ?? me.data.email
  const displayNameValue = displayName ?? me.data.displayName ?? ''
  // As the API compares them.
  const changingEmail = emailValue !== me.data.email

  function save(event: FormEvent) {
    event.preventDefault()
    const confirmation = changingEmail ? { currentPassword: currentPassword || undefined, twoFactorCode: twoFactorCode || undefined } : {}
    update.mutate(
      { email: emailValue, displayName: displayNameValue || null, ...confirmation },
      {
        // Back to the saved email: a new one only applies once it's confirmed.
        onSuccess: () => {
          setEmail(null)
          setCurrentPassword('')
          setTwoFactorCode('')
        },
      },
    )
  }

  const sentTo = update.data?.confirmationSentTo
  const saved = sentTo ? t('settings.profileSavedEmail', { email: sentTo }) : t('settings.profileSaved')

  return (
    <Section title={t('settings.profile')} description={t('settings.profileDescription')}>
      <PicturePicker
        label={t('settings.picture')}
        preview={<UserAvatar size="lg" className="size-16" email={me.data.email} name={me.data.displayName} pictureUrl={me.data.pictureUrl} />}
        hasPicture={!!me.data.pictureUrl}
        upload={uploadPicture}
        remove={removePicture}
        help={
          options.data?.gravatar
            ? t('settings.pictureHelpGravatar')
            : t('settings.pictureHelp')
        }
      />
      <form onSubmit={save} className="mt-6 space-y-4">
        <Field label={t('settings.email')}>
          <Input type="email" required value={emailValue} onChange={(e) => setEmail(e.target.value)} />
        </Field>
        {changingEmail && (
          <ConfirmItsYou
            hasPassword={me.data.hasPassword}
            twoFactorEnabled={me.data.twoFactorEnabled}
            password={currentPassword}
            code={twoFactorCode}
            onPassword={setCurrentPassword}
            onCode={setTwoFactorCode}
          />
        )}
        <Field label={t('settings.displayName')}>
          <Input value={displayNameValue} maxLength={100} onChange={(e) => setDisplayName(e.target.value)} />
        </Field>
        <Result error={update.error} success={update.isSuccess && saved} />
        <Button type="submit" disabled={update.isPending}>
          {t('settings.saveProfile')}
        </Button>
      </form>
    </Section>
  )
}

function PasswordSection() {
  const { t } = useTranslation()
  const change = useChangePassword()
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const mismatch = confirmPassword.length > 0 && confirmPassword !== newPassword

  function submit(event: FormEvent, close: () => void) {
    event.preventDefault()
    if (mismatch) return
    change.mutate(
      { currentPassword, newPassword },
      {
        onSuccess: () => {
          setCurrentPassword('')
          setNewPassword('')
          setConfirmPassword('')
          close()
        },
      },
    )
  }

  return (
    <Section title={t('settings.password')} description={t('settings.passwordDescription')}>
      {change.isSuccess && (
        <div className="mb-3">
          <Result error={null} success={t('settings.passwordChanged')} />
        </div>
      )}
      <Reveal label={t('settings.changePassword')} adds={false}>
        {(close) => (
          <form onSubmit={(e) => submit(e, close)} className="space-y-4">
            <Field label={t('settings.currentPassword')}>
              <Input type="password" required autoComplete="current-password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} />
            </Field>
            <Field label={t('auth.newPassword')}>
              <Input type="password" required autoComplete="new-password" minLength={8} value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
            </Field>
            <Field label={t('auth.confirmNewPassword')}>
              <Input type="password" required autoComplete="new-password" minLength={8} value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} />
            </Field>
            {mismatch && <p role="alert" className="text-sm text-destructive">{t('settings.newPasswordsDontMatch')}</p>}
            <Result error={change.error} />
            <RevealActions close={close}>
              <Button type="submit" disabled={change.isPending || mismatch}>
                {t('settings.saveNewPassword')}
              </Button>
            </RevealActions>
          </form>
        )}
      </Reveal>
    </Section>
  )
}

function PasskeyRow({ passkey }: { passkey: { id: string; name: string; createdAt: string } }) {
  const { t } = useTranslation()
  const rename = useRenamePasskey()
  const remove = useRemovePasskey()
  const [name, setName] = useState<string | null>(null)
  const error = rename.error ?? remove.error

  return (
    <li className="text-sm">
      <div className="flex items-center gap-2">
        {name === null ? (
          <span className="flex-1">
            {passkey.name}{' '}
            <span className="text-muted-foreground">· {t('settings.passkeyAdded', { date: formatDate(passkey.createdAt) })}</span>
          </span>
        ) : (
          <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} className="flex-1" />
        )}
        {name === null ? (
          <Button variant="outline" type="button" onClick={() => setName(passkey.name)}>
            {t('common.rename')}
          </Button>
        ) : (
          <Button variant="outline"
            type="button"
            disabled={!name.trim() || rename.isPending}
            onClick={() => rename.mutate({ id: passkey.id, name }, { onSuccess: () => setName(null) })}
          >
            {t('common.save')}
          </Button>
        )}
        <Button variant="outline"
          type="button"
          disabled={remove.isPending}
          onClick={() => remove.mutate(passkey.id)}
        >
          {t('common.remove')}
        </Button>
      </div>
      {error && <p role="alert" className="mt-1 text-destructive">{error.message}</p>}
    </li>
  )
}

function PasskeysSection() {
  const { t } = useTranslation()
  const passkeys = usePasskeys()
  const add = useAddPasskey()
  const [name, setName] = useState('')

  if (!passkeysSupported()) return null

  function submit(event: FormEvent, close: () => void) {
    event.preventDefault()
    add.mutate(name, { onSuccess: () => { setName(''); close() } })
  }

  return (
    <Section
      title={t('settings.passkeys')}
      description={t('settings.passkeysDescription')}
    >
      <ul className="mb-4 space-y-2">
        {passkeys.data?.map((passkey) => <PasskeyRow key={passkey.id} passkey={passkey} />)}
        {passkeys.data?.length === 0 && <li className="text-sm text-muted-foreground">{t('settings.noPasskeys')}</li>}
      </ul>
      <div className="mb-3 empty:hidden">
        <Result error={add.error && !isCancelled(add.error) ? add.error : null} success={add.isSuccess && t('settings.passkeyAddedDone')} />
      </div>
      <Reveal label={t('settings.addPasskey')}>
        {(close) => (
          <form onSubmit={(e) => submit(e, close)} className="space-y-4">
            <Field label={t('settings.passkeyNameLabel')}>
              <Input placeholder={t('settings.passkeyNamePlaceholder')} value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
            </Field>
            <RevealActions close={close}>
              <Button type="submit" disabled={add.isPending}>
                {t('settings.addPasskey')}
              </Button>
            </RevealActions>
          </form>
        )}
      </Reveal>
    </Section>
  )
}

// The API sends the browser back here after linking a provider, with the result in the URL
// fragment (#linked=Google or #error=...).
function readLinkResult(): { linked?: string; error?: string } {
  const fragment = new URLSearchParams(window.location.hash.slice(1))
  return { linked: fragment.get('linked') ?? undefined, error: fragment.get('error') ?? undefined }
}

function SignInMethodsSection() {
  const { t } = useTranslation()
  const options = useAuthOptions()
  const logins = useExternalLogins()
  const remove = useRemoveExternalLogin()
  const [linkResult] = useState(readLinkResult)
  // Then remove it from the address bar, so a reload doesn't show it again.
  useEffect(() => {
    if (window.location.hash) window.history.replaceState(null, '', window.location.pathname)
  }, [])
  const [linkError, setLinkError] = useState<string | null>(null)
  const providers = options.data?.externalProviders ?? []

  if (providers.length === 0 && (logins.data?.length ?? 0) === 0) return null

  const linked = logins.data ?? []
  const unlinked = providers.filter((p) => !linked.some((l) => l.provider === p.name))

  return (
    <Section title={t('settings.signInMethods')} description={t('settings.signInMethodsDescription')}>
      <ul className="mb-4 space-y-2">
        {linked.map((login) => (
          <li key={login.provider} className="flex items-center justify-between text-sm">
            <span>{login.displayName}</span>
            <Button variant="outline"
              type="button"
              disabled={remove.isPending}
              onClick={() => remove.mutate(login.provider)}
            >
              {t('common.remove')}
            </Button>
          </li>
        ))}
        {linked.length === 0 && <li className="text-sm text-muted-foreground">{t('settings.noProviders')}</li>}
      </ul>
      <div className="flex flex-wrap gap-2">
        {unlinked.map((provider) => (
          <Button variant="outline" size="sm"
            key={provider.name}
            type="button"
            onClick={() => startLinkingExternalLogin(provider.name).catch((e: Error) => setLinkError(e.message))}
          >
            {t('settings.linkProvider', { provider: provider.displayName })}
          </Button>
        ))}
      </div>
      <div className="mt-3">
        <Result
          error={remove.error ?? (linkError || linkResult.error ? new Error(linkError ?? linkResult.error) : null)}
          success={linkResult.linked && t('settings.providerLinked', { provider: linkResult.linked })}
        />
      </div>
    </Section>
  )
}

function DeleteAccountSection() {
  const { t } = useTranslation()
  const me = useMe()
  const deleteAccount = useDeleteAccount()
  const navigate = useNavigate()
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [typedEmail, setTypedEmail] = useState('')
  // Until the account has loaded, ask for the password, as most accounts have one.
  const hasPassword = me.data?.hasPassword ?? true
  const twoFactorEnabled = me.data?.twoFactorEnabled ?? false
  // With nothing else to ask for (signing in only with Google, GitHub or a passkey), typing the
  // email address makes sure it isn't deleted with one click.
  const askForEmail = !hasPassword && !twoFactorEnabled
  const emailMatches = !askForEmail || typedEmail.trim().toLowerCase() === me.data?.email.toLowerCase()

  function submit(event: FormEvent) {
    event.preventDefault()
    if (!emailMatches) return
    deleteAccount.mutate({ password: password || undefined, twoFactorCode: code || undefined }, {
      onSuccess: () => {
        // Leave the protected page before signing out, so the redirect goes home, not to /login.
        navigate('/', { replace: true, state: { notice: t('settings.accountDeleted') } satisfies HomeLocationState })
        setTokens(null)
      },
    })
  }

  return (
    <Section title={t('settings.deleteAccount')} tone="danger" description={t('settings.deleteAccountDescription')}>
      <Reveal label={t('settings.deleteMyAccount')} adds={false} tone="danger">
        {(close) => (
      <form onSubmit={submit} className="space-y-4">
        <ConfirmItsYou
          hasPassword={hasPassword}
          twoFactorEnabled={twoFactorEnabled}
          password={password}
          code={code}
          onPassword={setPassword}
          onCode={setCode}
        />
        {askForEmail && (
          <Field label={t('settings.typeEmail')}>
            <Input type="email" required autoComplete="off" value={typedEmail} onChange={(e) => setTypedEmail(e.target.value)} />
          </Field>
        )}
        <Result error={deleteAccount.error} />
        <RevealActions close={close}>
          <Button variant="destructive" type="submit" disabled={deleteAccount.isPending || !emailMatches}>
            {t('settings.deleteMyAccount')}
          </Button>
        </RevealActions>
      </form>
        )}
      </Reveal>
    </Section>
  )
}

// The Settings pages' contents, one per tab (SettingsLayout): routes/settings-*.tsx.
export function ProfileSettings() {
  return <ProfileSection />
}

export function SecuritySettings() {
  return (
    <>
      <PasswordSection />
      <PasskeysSection />
      <TwoFactorSection />
      <SessionsSection />
      <SignInMethodsSection />
    </>
  )
}

export function PreferenceSettings() {
  return (
    <>
      <EmailPreferencesSection />
      <PreferencesSection />
      <DownloadDataSection />
      <DeleteAccountSection />
    </>
  )
}
