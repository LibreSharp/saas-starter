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
  return (
    <>
      {hasPassword && (
        <Field label="Your password, to confirm it's you">
          <Input type="password" required autoComplete="current-password" value={password} onChange={(e) => onPassword(e.target.value)} />
        </Field>
      )}
      {twoFactorEnabled && (
        <Field label="Code from your authenticator app (or a recovery code)">
          <Input required autoComplete="one-time-code" value={code} onChange={(e) => onCode(e.target.value)} />
        </Field>
      )}
    </>
  )
}

function ProfileSection() {
  const me = useMe()
  const update = useUpdateProfile()
  const uploadPicture = useUploadPicture()
  const removePicture = useRemovePicture()
  const options = useAuthOptions()
  const [email, setEmail] = useState<string | null>(null)
  const [displayName, setDisplayName] = useState<string | null>(null)
  const [currentPassword, setCurrentPassword] = useState('')
  const [twoFactorCode, setTwoFactorCode] = useState('')

  if (me.isPending) return <Section title="Profile"><p className="text-muted-foreground">Loading…</p></Section>
  if (me.isError) return <Section title="Profile"><Result error={me.error} /></Section>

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
  const saved = sentTo
    ? `Profile saved. To change your email, open the link we've sent to ${sentTo}.`
    : 'Profile saved.'

  return (
    <Section title="Profile" description="Your picture and name, as others in the app see them, and the email you log in with.">
      <PicturePicker
        label="picture"
        preview={<UserAvatar size="lg" className="size-16" email={me.data.email} name={me.data.displayName} pictureUrl={me.data.pictureUrl} />}
        hasPicture={!!me.data.pictureUrl}
        upload={uploadPicture}
        remove={removePicture}
        help={
          options.data?.gravatar
            ? 'Without one, your Gravatar is shown if you have one, otherwise your initials.'
            : 'Without one, your initials are shown.'
        }
      />
      <form onSubmit={save} className="mt-6 space-y-4">
        <Field label="Email (you log in with this)">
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
        <Field label="Display name (optional)">
          <Input value={displayNameValue} maxLength={100} onChange={(e) => setDisplayName(e.target.value)} />
        </Field>
        <Result error={update.error} success={update.isSuccess && saved} />
        <Button type="submit" disabled={update.isPending}>
          Save profile
        </Button>
      </form>
    </Section>
  )
}

function PasswordSection() {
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
    <Section title="Password" description="Changing it signs out your other sessions.">
      {change.isSuccess && (
        <div className="mb-3">
          <Result error={null} success="Password changed. Your other sessions have been signed out." />
        </div>
      )}
      <Reveal label="Change password" adds={false}>
        {(close) => (
          <form onSubmit={(e) => submit(e, close)} className="space-y-4">
            <Field label="Current password">
              <Input type="password" required autoComplete="current-password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} />
            </Field>
            <Field label="New password">
              <Input type="password" required autoComplete="new-password" minLength={8} value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
            </Field>
            <Field label="Confirm new password">
              <Input type="password" required autoComplete="new-password" minLength={8} value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} />
            </Field>
            {mismatch && <p role="alert" className="text-sm text-destructive">The new passwords don't match.</p>}
            <Result error={change.error} />
            <RevealActions close={close}>
              <Button type="submit" disabled={change.isPending || mismatch}>
                Save new password
              </Button>
            </RevealActions>
          </form>
        )}
      </Reveal>
    </Section>
  )
}

function PasskeyRow({ passkey }: { passkey: { id: string; name: string; createdAt: string } }) {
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
            <span className="text-muted-foreground">· added {formatDate(passkey.createdAt)}</span>
          </span>
        ) : (
          <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} className="flex-1" />
        )}
        {name === null ? (
          <Button variant="outline" type="button" onClick={() => setName(passkey.name)}>
            Rename
          </Button>
        ) : (
          <Button variant="outline"
            type="button"
            disabled={!name.trim() || rename.isPending}
            onClick={() => rename.mutate({ id: passkey.id, name }, { onSuccess: () => setName(null) })}
          >
            Save
          </Button>
        )}
        <Button variant="outline"
          type="button"
          disabled={remove.isPending}
          onClick={() => remove.mutate(passkey.id)}
        >
          Remove
        </Button>
      </div>
      {error && <p role="alert" className="mt-1 text-destructive">{error.message}</p>}
    </li>
  )
}

function PasskeysSection() {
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
      title="Passkeys"
      description="Log in with your fingerprint, face or device PIN instead of a password. A passkey stays on your device (or in your password manager) and works only on this site."
    >
      <ul className="mb-4 space-y-2">
        {passkeys.data?.map((passkey) => <PasskeyRow key={passkey.id} passkey={passkey} />)}
        {passkeys.data?.length === 0 && <li className="text-sm text-muted-foreground">No passkeys yet.</li>}
      </ul>
      <div className="mb-3 empty:hidden">
        <Result error={add.error && !isCancelled(add.error) ? add.error : null} success={add.isSuccess && 'Passkey added.'} />
      </div>
      <Reveal label="Add a passkey">
        {(close) => (
          <form onSubmit={(e) => submit(e, close)} className="space-y-4">
            <Field label="A name for it, to tell your passkeys apart">
              <Input placeholder="Name, e.g. Laptop" value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
            </Field>
            <RevealActions close={close}>
              <Button type="submit" disabled={add.isPending}>
                Add a passkey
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
    <Section title="Sign-in methods" description="Accounts elsewhere that you can log in with.">
      <ul className="mb-4 space-y-2">
        {linked.map((login) => (
          <li key={login.provider} className="flex items-center justify-between text-sm">
            <span>{login.displayName}</span>
            <Button variant="outline"
              type="button"
              disabled={remove.isPending}
              onClick={() => remove.mutate(login.provider)}
            >
              Remove
            </Button>
          </li>
        ))}
        {linked.length === 0 && <li className="text-sm text-muted-foreground">No providers linked.</li>}
      </ul>
      <div className="flex flex-wrap gap-2">
        {unlinked.map((provider) => (
          <Button variant="outline" size="sm"
            key={provider.name}
            type="button"
            onClick={() => startLinkingExternalLogin(provider.name).catch((e: Error) => setLinkError(e.message))}
          >
            Link {provider.displayName}
          </Button>
        ))}
      </div>
      <div className="mt-3">
        <Result
          error={remove.error ?? (linkError || linkResult.error ? new Error(linkError ?? linkResult.error) : null)}
          success={linkResult.linked && `${linkResult.linked} is now linked: you can use it to log in.`}
        />
      </div>
    </Section>
  )
}

function DeleteAccountSection() {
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
        navigate('/', { replace: true, state: { notice: 'Your account has been deleted.' } satisfies HomeLocationState })
        setTokens(null)
      },
    })
  }

  return (
    <Section title="Delete account" tone="danger" description="This permanently deletes your account and all your todos. It can't be undone.">
      <Reveal label="Delete my account" adds={false} tone="danger">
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
          <Field label="Type your email address to confirm">
            <Input type="email" required autoComplete="off" value={typedEmail} onChange={(e) => setTypedEmail(e.target.value)} />
          </Field>
        )}
        <Result error={deleteAccount.error} />
        <RevealActions close={close}>
          <Button variant="destructive" type="submit" disabled={deleteAccount.isPending || !emailMatches}>
            Delete my account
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
