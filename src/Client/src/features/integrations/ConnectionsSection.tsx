import { useTranslation } from 'react-i18next'
import { Button } from '@/components/ui/button'
import { Section } from '../../components/Section'
import { timeAgo } from '../../lib/timeAgo'
import { useConnections, useDisconnect } from './connectQueries'

// Settings: the AI assistants and apps this person has connected (through the API's
// authorization server), and disconnecting them; it stops working at once.
export function ConnectionsSection() {
  const { t } = useTranslation()
  const connections = useConnections()
  const disconnect = useDisconnect()

  if (connections.isPending) return <Section title={t('connections.title')}><p className="text-muted-foreground">{t('common.loading')}</p></Section>
  if (connections.isError) return <Section title={t('connections.title')}><p role="alert" className="text-sm text-destructive">{connections.error.message}</p></Section>

  return (
    <Section title={t('connections.title')} description={t('connections.description')}>
      {connections.data.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t('connections.none')}</p>
      ) : (
        <ul aria-label={t('connections.title')} className="divide-y divide-border">
          {connections.data.map((connection) => (
            <li key={connection.id} className="flex items-center justify-between gap-4 py-2 text-sm">
              <div>
                <div className="font-medium">{connection.clientName}</div>
                <div className="text-muted-foreground">
                  {connection.scopes.map((scope) => t(`connect.scopeNames.${scope.replace(':', '_')}`)).join(', ')} ·{' '}
                  {connection.lastUsedAt ? t('connections.lastUsed', { when: timeAgo(connection.lastUsedAt) }) : t('connections.neverUsed')}
                </div>
              </div>
              <Button variant="outline" size="sm" type="button" disabled={disconnect.isPending} onClick={() => disconnect.mutate(connection.id)}>
                {t('connections.disconnect')}
              </Button>
            </li>
          ))}
        </ul>
      )}
      {disconnect.error && <p role="alert" className="mt-3 text-sm text-destructive">{disconnect.error.message}</p>}
    </Section>
  )
}
