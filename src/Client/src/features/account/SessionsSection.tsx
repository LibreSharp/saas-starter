import { useState, type FormEvent } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { cn } from '@/lib/utils'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Section } from '../../components/Section'
import { timeAgo } from '../../lib/timeAgo'
import { describeDevice } from '../../lib/userAgent'
import { useMe, useSessions, useSignOutSession } from './accountQueries'
import { ConfirmItsYou } from './ConfirmItsYou'
import { formatDateTime } from '@/lib/format'

// How many other sessions show before "Show all".
const shownAtFirst = 3

// A time in words ("5 minutes ago"), with the exact time on hover.
function When({ at }: { at: string }) {
  return (
    <time dateTime={at} title={formatDateTime(at)}>
      {timeAgo(at)}
    </time>
  )
}

// Settings: the user's sessions (one per sign-in on a device), and signing them out. The API asks
// for the password and two-factor code first, if the account has them.
export function SessionsSection() {
  const { t } = useTranslation()
  const sessions = useSessions()
  const signOut = useSignOutSession()
  const me = useMe()
  const [showAll, setShowAll] = useState(false)
  // The session (or 'others') waiting for the user to confirm it's them.
  const [confirming, setConfirming] = useState<string | null>(null)
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  // Until the account has loaded, ask for the password, as most accounts have one.
  const hasPassword = me.data?.hasPassword ?? true
  const twoFactorEnabled = me.data?.twoFactorEnabled ?? false

  function close() {
    setConfirming(null)
    setPassword('')
    setCode('')
    signOut.reset()
  }

  function ask(id: string) {
    close()
    if (hasPassword || twoFactorEnabled) setConfirming(id)
    else signOut.mutate({ id })
  }

  function confirm(event: FormEvent) {
    event.preventDefault()
    signOut.mutate({ id: confirming!, password: password || undefined, twoFactorCode: code || undefined }, { onSuccess: close })
  }

  if (sessions.isPending) return <Section title={t('sessions.title')}><p className="text-muted-foreground">{t('common.loading')}</p></Section>
  if (sessions.isError) return <Section title={t('sessions.title')}><p role="alert" className="text-sm text-destructive">{sessions.error.message}</p></Section>

  const others = sessions.data.filter((session) => !session.current)
  // This device first, then the most recently used; just a few unless asked for all of them.
  const ordered = [
    ...sessions.data.filter((session) => session.current),
    ...[...others].sort((a, b) => new Date(b.lastActiveAt).getTime() - new Date(a.lastActiveAt).getTime()),
  ]
  const hidden = showAll ? 0 : Math.max(0, ordered.length - (shownAtFirst + 1))
  const shown = hidden > 0 ? ordered.slice(0, shownAtFirst + 1) : ordered

  return (
    <Section title={t('sessions.title')} description={t('sessions.description')}>
      <ul aria-label={t('sessions.title')} className={cn('divide-y divide-border', (others.length > 0 || hidden > 0) && 'mb-4')}>
        {shown.map((session) => (
          <li key={session.id} className="flex items-center justify-between gap-4 py-2 text-sm">
            <div>
              <div className="flex items-center gap-2">
                <span className="font-medium">{describeDevice(session.userAgent)}</span>
                {session.current && <Badge variant="secondary">{t('sessions.thisDevice')}</Badge>}
              </div>
              <div className="text-muted-foreground">
                {session.current ? t('sessions.activeNow') : <Trans i18nKey="sessions.active" components={{ when: <When at={session.lastActiveAt} /> }} />} ·{' '}
                <Trans i18nKey="sessions.signedIn" components={{ when: <When at={session.startedAt} /> }} />
              </div>
            </div>
            {!session.current && (
              <Button variant="outline" size="sm" type="button" disabled={signOut.isPending} onClick={() => ask(session.id)}>
                {t('sessions.signOut')}
              </Button>
            )}
          </li>
        ))}
      </ul>
      {confirming && (
        <form onSubmit={confirm} aria-label={t('sessions.confirm')} className="mb-4 space-y-3 rounded-lg border bg-muted/30 p-4">
          <p className="text-sm">{t('sessions.confirm')}</p>
          <ConfirmItsYou
            hasPassword={hasPassword}
            twoFactorEnabled={twoFactorEnabled}
            password={password}
            code={code}
            onPassword={setPassword}
            onCode={setCode}
          />
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={signOut.isPending}>
              {confirming === 'others' ? t('sessions.signOutOthers') : t('sessions.signOut')}
            </Button>
            <Button type="button" variant="ghost" onClick={close}>
              {t('common.cancel')}
            </Button>
          </div>
        </form>
      )}
      {signOut.error && <p role="alert" className="mb-3 text-sm text-destructive">{signOut.error.message}</p>}
      <div className="flex flex-wrap gap-2">
        {hidden > 0 && (
          <Button variant="ghost" type="button" onClick={() => setShowAll(true)}>
            {t('sessions.showAll', { count: ordered.length })}
          </Button>
        )}
        {others.length > 0 && (
          <Button variant="outline" type="button" disabled={signOut.isPending} onClick={() => ask('others')}>
            {t('sessions.signOutOthers')}
          </Button>
        )}
      </div>
    </Section>
  )
}
