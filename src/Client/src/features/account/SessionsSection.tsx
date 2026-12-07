import { useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { cn } from '@/lib/utils'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Section } from '../../components/Section'
import { timeAgo } from '../../lib/timeAgo'
import { describeDevice } from '../../lib/userAgent'
import { useSessions, useSignOutSession } from './accountQueries'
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

// Settings: the user's sessions (one per sign-in on a device), and signing them out.
export function SessionsSection() {
  const { t } = useTranslation()
  const sessions = useSessions()
  const signOut = useSignOutSession()
  const [showAll, setShowAll] = useState(false)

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
              <Button variant="outline" size="sm" type="button" disabled={signOut.isPending} onClick={() => signOut.mutate(session.id)}>
                {t('sessions.signOut')}
              </Button>
            )}
          </li>
        ))}
      </ul>
      {signOut.error && <p role="alert" className="mb-3 text-sm text-destructive">{signOut.error.message}</p>}
      <div className="flex flex-wrap gap-2">
        {hidden > 0 && (
          <Button variant="ghost" type="button" onClick={() => setShowAll(true)}>
            {t('sessions.showAll', { count: ordered.length })}
          </Button>
        )}
        {others.length > 0 && (
          <Button variant="outline" type="button" disabled={signOut.isPending} onClick={() => signOut.mutate('others')}>
            {t('sessions.signOutOthers')}
          </Button>
        )}
      </div>
    </Section>
  )
}
