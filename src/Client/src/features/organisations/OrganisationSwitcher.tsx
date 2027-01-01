import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { Link } from 'react-router'
import { Building2Icon, ChevronsUpDownIcon, PlusIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import { AppName } from '../../components/Layout'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuRadioGroup,
  DropdownMenuRadioItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Notice } from '../../components/Messages'
import { useQueryClient } from '@tanstack/react-query'
import { getOrganisationId, subscribeTokens } from '../../lib/api/authTokens'
import { onOrganisationLost } from '../../lib/api/client'
import { useAuth } from '../auth/useAuth'
import { useOrganisations, useSwitchOrganisation } from './organisationQueries'
import { OrganisationAvatar } from '../account/UserAvatar'
import { useTranslation } from 'react-i18next'

// The top of the sidebar for signed-in users: the app's name, or, for someone with more than one
// organisation, a picker: the current one, opening a menu of the others and its settings. Every page shows the
// current organisation's data, so when the organisation in the tokens changes (switching here,
// joining one, or leaving one) the cached data is dropped and refetched.
export function OrganisationSwitcher() {
  const { isAuthenticated } = useAuth()
  if (!isAuthenticated) return null
  return <SignedInSwitcher />
}

function SignedInSwitcher() {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const organisations = useOrganisations()
  const switchTo = useSwitchOrganisation()
  const organisationId = useSyncExternalStore(subscribeTokens, getOrganisationId, () => null)

  const previous = useRef(organisationId)
  useEffect(() => {
    if (previous.current !== organisationId) {
      previous.current = organisationId
      void queryClient.resetQueries()
    }
  }, [organisationId, queryClient])

  // Removed from the organisation (or it was deleted) mid-session: the session moved to another
  // of the user's organisations, and what they were doing wasn't done (lib/api/client.ts).
  const [lost, setLost] = useState(false)
  useEffect(() => onOrganisationLost(() => setLost(true)), [])

  const current = organisations.data?.find((o) => o.isCurrent)
  if (!organisations.data) return <div className="h-10" />

  return (
    <>
      {organisations.data.length < 2 ? (
        <AppName />
      ) : (
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button
              variant="ghost"
              data-menu="organisation"
              disabled={switchTo.isPending}
              className="h-10 w-full min-w-0 justify-start gap-2.5 px-1.5"
            >
              {current && <OrganisationAvatar size="sm" name={current.name} logoUrl={current.logoUrl} />}
              <span className="sr-only">{t('organisation.title')}: </span>
              <span className="min-w-0 flex-1 truncate text-left text-sm font-semibold">{current?.name ?? t('organisation.title')}</span>
              <ChevronsUpDownIcon aria-hidden="true" className="text-muted-foreground" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="start" className="w-(--radix-dropdown-menu-trigger-width) min-w-56">
            <DropdownMenuLabel className="text-xs font-normal text-muted-foreground">{t('organisation.organisations')}</DropdownMenuLabel>
            <DropdownMenuRadioGroup value={current?.id ?? ''} onValueChange={(id) => switchTo.mutate(id)}>
              {organisations.data.map((o) => (
                <DropdownMenuRadioItem key={o.id} value={o.id} className="gap-2">
                  <OrganisationAvatar size="sm" name={o.name} logoUrl={o.logoUrl} />
                  <span className="min-w-0 flex-1 truncate">{o.name}</span>
                  {o.requiresTwoFactor && !o.isCurrent && <span className="text-xs text-muted-foreground">{t('organisation.needsTwoFactor')}</span>}
                </DropdownMenuRadioItem>
              ))}
            </DropdownMenuRadioGroup>
            <DropdownMenuSeparator />
            <DropdownMenuItem asChild>
              <Link to="/organisation">
                <Building2Icon aria-hidden="true" />
                {t('organisation.title')}
              </Link>
            </DropdownMenuItem>
            <DropdownMenuItem asChild>
              <Link to="/organisation/new">
                <PlusIcon aria-hidden="true" />
                {t('organisation.newTitle')}
              </Link>
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      )}
      {switchTo.error && (
        <Notice tone="warning" className="fixed right-4 bottom-4 z-50 max-w-sm shadow-lg">
          <span role="alert">{switchTo.error.message}</span>{' '}
          <Button variant="link" size="sm" className="h-auto px-0" onClick={() => switchTo.reset()}>
            {t('todos.dismiss')}
          </Button>
        </Notice>
      )}
      {lost && (
        <Notice tone="warning" className="fixed right-4 bottom-4 z-50 max-w-sm shadow-lg">
          <span role="alert">
            {t('organisation.lost', { name: current?.name ?? t('organisation.another') })}
          </span>{' '}
          <Button variant="link" size="sm" className="h-auto px-0" onClick={() => setLost(false)}>
            {t('todos.dismiss')}
          </Button>
        </Notice>
      )}
    </>
  )
}
