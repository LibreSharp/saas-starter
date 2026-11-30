import { useId, useState, type FormEvent } from 'react'
import { renderSVG } from 'uqr'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Section } from '../../components/Section'
import { useDisableTwoFactor, useStartTwoFactorSetup, useTwoFactor, useTwoFactorCodes } from './accountQueries'

const description =
  'Ask for a code from an authenticator app (such as Google Authenticator, Microsoft Authenticator or 1Password) when you log in with your password, Google or GitHub. Passkeys are already two factors, so they don’t ask.'

// Settings: two-factor authentication with an authenticator app (Identity/TwoFactor.cs in the API).
export function TwoFactorSection() {
  const status = useTwoFactor()
  // Recovery codes from turning it on or asking for new ones, shown until the user has saved them.
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null)

  if (status.isPending) return <Section title="Two-factor authentication"><p className="text-muted-foreground">Loading…</p></Section>
  if (status.isError) return <Section title="Two-factor authentication"><p role="alert" className="text-sm text-destructive">{status.error.message}</p></Section>

  return (
    <Section title="Two-factor authentication" description={description}>
      {status.data.neededForBackOffice && !recoveryCodes && (
        <p role="status" className="mb-4 text-sm font-medium">You need this to use the back office.</p>
      )}
      {recoveryCodes ? (
        <RecoveryCodes codes={recoveryCodes} onDone={() => setRecoveryCodes(null)} />
      ) : status.data.enabled ? (
        <TurnedOn recoveryCodesLeft={status.data.recoveryCodesLeft} onNewCodes={setRecoveryCodes} />
      ) : (
        <Setup onTurnedOn={setRecoveryCodes} />
      )}
    </Section>
  )
}

function Setup({ onTurnedOn }: { onTurnedOn: (codes: string[]) => void }) {
  const start = useStartTwoFactorSetup()
  const enable = useTwoFactorCodes('enable')
  const [code, setCode] = useState('')
  const codeId = useId()

  if (!start.data) {
    return (
      <>
        {start.error && <p role="alert" className="mb-3 text-sm text-destructive">{start.error.message}</p>}
        <Button type="button" disabled={start.isPending} onClick={() => start.mutate()}>
          Set up two-factor authentication
        </Button>
      </>
    )
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    enable.mutate(code, { onSuccess: onTurnedOn })
  }

  // A data: URL, which the Content-Security-Policy allows for images.
  const qrCode = `data:image/svg+xml;utf8,${encodeURIComponent(renderSVG(start.data.authenticatorUri, { border: 2 }))}`

  return (
    <form onSubmit={submit} className="space-y-4">
      <p className="text-sm">1. Scan this QR code with your authenticator app.</p>
      <img src={qrCode} alt="QR code for your authenticator app" className="size-44 rounded-md bg-white p-1" />
      <p className="text-sm text-muted-foreground">
        Can’t scan it? Enter this key instead: <code className="font-mono text-foreground">{start.data.sharedKey}</code>
      </p>
      <label htmlFor={codeId} className="block text-sm">
        2. Enter the 6-digit code the app shows.
      </label>
      <Input
        id={codeId}
        required
        inputMode="numeric"
        autoComplete="one-time-code"
        maxLength={7}
        value={code}
        onChange={(event) => setCode(event.target.value)}
        className="w-40"
      />
      {enable.error && <p role="alert" className="text-sm text-destructive">{enable.error.message}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={enable.isPending}>
          Turn on
        </Button>
        <Button type="button" variant="outline" onClick={() => start.reset()}>
          Cancel
        </Button>
      </div>
    </form>
  )
}

function RecoveryCodes({ codes, onDone }: { codes: string[]; onDone: () => void }) {
  const [copied, setCopied] = useState(false)
  const text = codes.join('\n')

  function download() {
    const url = URL.createObjectURL(new Blob([`${text}\n`], { type: 'text/plain' }))
    const link = document.createElement('a')
    link.href = url
    link.download = 'recovery-codes.txt'
    link.click()
    URL.revokeObjectURL(url)
  }

  return (
    <div className="space-y-4">
      <p role="status" className="text-sm">
        Save these recovery codes somewhere safe, such as your password manager. If you lose your phone, each one lets you
        log in once. They won’t be shown again.
      </p>
      <ul aria-label="Recovery codes" className="grid gap-1 sm:grid-cols-2 rounded-md bg-muted p-3 font-mono text-sm">
        {codes.map((code) => (
          <li key={code}>{code}</li>
        ))}
      </ul>
      <div className="flex flex-wrap gap-2">
        <Button
          type="button"
          variant="outline"
          onClick={() => void navigator.clipboard.writeText(text).then(() => setCopied(true))}
        >
          {copied ? 'Copied' : 'Copy'}
        </Button>
        <Button type="button" variant="outline" onClick={download}>
          Download
        </Button>
        <Button type="button" onClick={onDone}>
          I’ve saved them
        </Button>
      </div>
    </div>
  )
}

function TurnedOn({ recoveryCodesLeft, onNewCodes }: { recoveryCodesLeft: number; onNewCodes: (codes: string[]) => void }) {
  const disable = useDisableTwoFactor()
  const newCodes = useTwoFactorCodes('recovery-codes')
  const [code, setCode] = useState('')
  const codeId = useId()
  const error = disable.error ?? newCodes.error
  const busy = disable.isPending || newCodes.isPending

  return (
    <div className="space-y-4">
      <p className="text-sm">
        <span className="font-medium">On.</span>{' '}
        <span className={recoveryCodesLeft <= 3 ? 'text-destructive' : 'text-muted-foreground'}>
          {recoveryCodesLeft === 1 ? '1 recovery code left.' : `${recoveryCodesLeft} recovery codes left.`}
          {recoveryCodesLeft <= 3 && ' Get new ones before you run out.'}
        </span>
      </p>
      <div className="space-y-2">
        <label htmlFor={codeId} className="block text-sm text-muted-foreground">
          To make a change, enter a code from your app (or a recovery code)
        </label>
        <Input id={codeId} autoComplete="one-time-code" maxLength={40} value={code} onChange={(e) => setCode(e.target.value)} className="w-72 max-w-full" />
      </div>
      {error && <p role="alert" className="text-sm text-destructive">{error.message}</p>}
      <div className="flex flex-wrap gap-2">
        <Button
          type="button"
          variant="outline"
          disabled={busy || !code.trim()}
          onClick={() => newCodes.mutate(code, { onSuccess: (codes) => { setCode(''); onNewCodes(codes) } })}
        >
          Get new recovery codes
        </Button>
        <Button
          type="button"
          variant="destructive"
          disabled={busy || !code.trim()}
          onClick={() => disable.mutate(code, { onSuccess: () => setCode('') })}
        >
          Turn off
        </Button>
      </div>
    </div>
  )
}
