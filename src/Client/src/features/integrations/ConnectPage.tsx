import { Trans, useTranslation } from 'react-i18next'
import { useSearchParams } from 'react-router'
import { AuthCard } from '../auth/AuthCard'
import { Button } from '@/components/ui/button'
import { requestFromSearch, useAuthorizationPrompt, useAuthorize } from './connectQueries'

// /connect/authorize: where an AI assistant or another app sends someone to connect it (the
// authorization_endpoint in the API's /.well-known/oauth-authorization-server). Being inside the
// signed-in pages, a signed-out person logs in first and comes back with the request intact. The API
// checks the request; what the person allows is the access shown, as them, in the organisation
// they're working in now, until they disconnect it in Settings.
export function ConnectPage() {
  const { t } = useTranslation()
  const [params] = useSearchParams()
  const request = requestFromSearch(params)
  const prompt = useAuthorizationPrompt(request)
  const authorize = useAuthorize(request)

  // The browser goes to the app's own address; nothing is shown after it.
  const answer = (approve: boolean) => authorize.mutate(approve, { onSuccess: (redirectUrl) => window.location.assign(redirectUrl) })

  return (
    <AuthCard title={t('connect.title')}>
      {prompt.isPending && <p className="text-muted-foreground">{t('common.loading')}</p>}
      {prompt.isError && <p role="alert" className="text-destructive">{prompt.error.message}</p>}
      {prompt.data && (
        <>
          <p className="mb-4 text-muted-foreground">
            <Trans i18nKey="connect.asking" values={{ app: prompt.data.clientName, organisation: prompt.data.organisationName }} components={{ strong: <strong /> }} />
          </p>
          {prompt.data.clientHost && (
            <p className="mb-4 text-sm">
              <Trans i18nKey="connect.describedBy" values={{ host: prompt.data.clientHost }} components={{ strong: <strong /> }} />
            </p>
          )}
          <ul aria-label={t('connect.access')} className="mb-4 list-disc space-y-1 pl-5 text-sm">
            {prompt.data.scopes.map((scope) => (
              <li key={scope}>{t(`connect.scopes.${scope.replace(':', '_')}`)}</li>
            ))}
          </ul>
          <p className="mb-2 text-sm text-muted-foreground">{t('connect.hint')}</p>
          <p className="mb-6 text-sm">{t('connect.returnsTo', { address: prompt.data.returnsTo })}</p>
          {prompt.data.returnsToThisComputer && <p className="mb-6 text-sm font-medium">{t('connect.thisComputer')}</p>}
          {authorize.error && <p role="alert" className="mb-3 text-sm text-destructive">{authorize.error.message}</p>}
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={authorize.isPending || authorize.isSuccess} onClick={() => answer(true)}>
              {t('connect.allow')}
            </Button>
            <Button type="button" variant="outline" disabled={authorize.isPending || authorize.isSuccess} onClick={() => answer(false)}>
              {t('connect.cancel')}
            </Button>
          </div>
        </>
      )}
    </AuthCard>
  )
}
