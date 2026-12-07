import { Trans, useTranslation } from 'react-i18next'
import { Link, useSearchParams } from 'react-router'
import { Button } from '@/components/ui/button'
import { AuthCard } from '../auth/AuthCard'
import { useUnsubscribe } from './notificationQueries'

// /unsubscribe?token=...: the link at the bottom of a notification email. It needs no login, and
// asks first, so a mail scanner that opens links doesn't unsubscribe anyone. (Mail apps' own
// "Unsubscribe" button posts straight to the API.)
export function UnsubscribePage() {
  const { t } = useTranslation()
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const unsubscribe = useUnsubscribe()

  return (
    <AuthCard title={t('notifications.unsubscribe')}>
      {unsubscribe.isSuccess ? (
        <p role="status">
          <Trans
            i18nKey="notifications.unsubscribed"
            values={{ description: unsubscribe.data.description.toLowerCase() }}
            components={{ settings: <Link to="/settings/preferences" className="underline" /> }}
          />
        </p>
      ) : (
        <>
          <p className="mb-6 text-muted-foreground">{t('notifications.unsubscribeAsk')}</p>
          {unsubscribe.isError && <p role="alert" className="mb-4 text-sm text-destructive">{unsubscribe.error.message}</p>}
          <Button disabled={token === '' || unsubscribe.isPending} onClick={() => unsubscribe.mutate(token)}>
            {t('notifications.unsubscribe')}
          </Button>
        </>
      )}
    </AuthCard>
  )
}
