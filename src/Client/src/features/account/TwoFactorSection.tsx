import { useId, useState, type FormEvent } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { renderSVG } from 'uqr'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Section } from '../../components/Section'
import { needsTwoFactorSetup } from '../../lib/api/authTokens'
import { useDisableTwoFactor, useStartTwoFactorSetup, useTwoFactor, useTwoFactorCodes } from './accountQueries'

// Settings: two-factor authentication with an authenticator app (Identity/TwoFactor.cs in the API).
export function TwoFactorSection() {
  const { t } = useTranslation()
  const status = useTwoFactor()
  // Recovery codes from turning it on or asking for new ones, shown until the user has saved them.
  const [recoveryCodes, setRecoveryCodes] = useState<string[] | null>(null)

  if (status.isPending) return <Section title={t('twoFactor.title')}><p className="text-muted-foreground">{t('common.loading')}</p></Section>
  if (status.isError) return <Section title={t('twoFactor.title')}><p role="alert" className="text-sm text-destructive">{status.error.message}</p></Section>

  return (
    <Section title={t('twoFactor.title')} description={t('twoFactor.description')}>
      {needsTwoFactorSetup() && !recoveryCodes && (
        <p role="status" className="mb-4 text-sm font-medium">{t('twoFactor.required')}</p>
      )}
      {status.data.neededForBackOffice && !needsTwoFactorSetup() && !recoveryCodes && (
        <p role="status" className="mb-4 text-sm font-medium">{t('twoFactor.neededForBackOffice')}</p>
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
  const { t } = useTranslation()
  const start = useStartTwoFactorSetup()
  const enable = useTwoFactorCodes('enable')
  const [code, setCode] = useState('')
  const codeId = useId()

  if (!start.data) {
    return (
      <>
        {start.error && <p role="alert" className="mb-3 text-sm text-destructive">{start.error.message}</p>}
        <Button type="button" disabled={start.isPending} onClick={() => start.mutate()}>
          {t('auth.adminTwoFactorTitle')}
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
      <p className="text-sm">{t('twoFactor.step1')}</p>
      <img src={qrCode} alt={t('twoFactor.qrAlt')} className="size-44 rounded-md bg-white p-1" />
      <p className="text-sm text-muted-foreground">
        <Trans i18nKey="twoFactor.cantScan" values={{ key: start.data.sharedKey }} components={{ code: <code className="font-mono text-foreground" /> }} />
      </p>
      <label htmlFor={codeId} className="block text-sm">
        {t('twoFactor.step2')}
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
          {t('twoFactor.turnOn')}
        </Button>
        <Button type="button" variant="outline" onClick={() => start.reset()}>
          {t('common.cancel')}
        </Button>
      </div>
    </form>
  )
}

function RecoveryCodes({ codes, onDone }: { codes: string[]; onDone: () => void }) {
  const { t } = useTranslation()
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
        {t('twoFactor.saveCodes')}
      </p>
      <ul aria-label={t('twoFactor.recoveryCodes')} className="grid gap-1 sm:grid-cols-2 rounded-md bg-muted p-3 font-mono text-sm">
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
          {copied ? t('twoFactor.copied') : t('twoFactor.copy')}
        </Button>
        <Button type="button" variant="outline" onClick={download}>
          {t('twoFactor.download')}
        </Button>
        <Button type="button" onClick={onDone}>
          {t('twoFactor.saved')}
        </Button>
      </div>
    </div>
  )
}

function TurnedOn({ recoveryCodesLeft, onNewCodes }: { recoveryCodesLeft: number; onNewCodes: (codes: string[]) => void }) {
  const { t } = useTranslation()
  const disable = useDisableTwoFactor()
  const newCodes = useTwoFactorCodes('recovery-codes')
  const [code, setCode] = useState('')
  const codeId = useId()
  const error = disable.error ?? newCodes.error
  const busy = disable.isPending || newCodes.isPending

  return (
    <div className="space-y-4">
      <p className="text-sm">
        <span className="font-medium">{t('twoFactor.on')}</span>{' '}
        <span className={recoveryCodesLeft <= 3 ? 'text-destructive' : 'text-muted-foreground'}>
          {t('twoFactor.codesLeft', { count: recoveryCodesLeft })}
          {recoveryCodesLeft <= 3 && ` ${t('twoFactor.getNew')}`}
        </span>
      </p>
      <div className="space-y-2">
        <label htmlFor={codeId} className="block text-sm text-muted-foreground">
          {t('twoFactor.toChange')}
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
          {t('twoFactor.newCodes')}
        </Button>
        <Button
          type="button"
          variant="destructive"
          disabled={busy || !code.trim()}
          onClick={() => disable.mutate(code, { onSuccess: () => setCode('') })}
        >
          {t('twoFactor.turnOff')}
        </Button>
      </div>
    </div>
  )
}
