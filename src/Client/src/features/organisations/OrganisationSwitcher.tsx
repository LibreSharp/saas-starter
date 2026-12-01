import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { Link } from 'react-router'
import { Building2Icon, ChevronsUpDownIcon, PlusIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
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

// The organisation picker at the top of the sidebar, for signed-in users: the current
// organisation, opening a menu of the user's others and its settings. Every page shows the
// current organisation's data, so when the organisation in the tokens changes (switching here,
// joining one, or leaving one) the cached data is dropped and refetched.
export function OrganisationSwitcher() {
  const { isAuthenticated } = useAuth()
  if (!isAuthenticated) return null
  return <SignedInSwitcher />
}

function SignedInSwitcher() {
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
      <DropdownMenu>
        <DropdownMenuTrigger asChild>
          <Button
            variant="ghost"
            data-menu="organisation"
            disabled={switchTo.isPending}
            className="h-10 w-full min-w-0 justify-start gap-2.5 px-1.5"
          >
            {current && <OrganisationAvatar size="sm" name={current.name} logoUrl={current.logoUrl} />}
            <span className="sr-only">Organisation: </span>
            <span className="min-w-0 flex-1 truncate text-left text-sm font-semibold">{current?.name ?? 'Organisation'}</span>
            <ChevronsUpDownIcon aria-hidden="true" className="text-muted-foreground" />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="start" className="w-(--radix-dropdown-menu-trigger-width) min-w-56">
          <DropdownMenuLabel className="text-xs font-normal text-muted-foreground">Organisations</DropdownMenuLabel>
          <DropdownMenuRadioGroup value={current?.id ?? ''} onValueChange={(id) => switchTo.mutate(id)}>
            {organisations.data.map((o) => (
              <DropdownMenuRadioItem key={o.id} value={o.id} className="gap-2">
                <OrganisationAvatar size="sm" name={o.name} logoUrl={o.logoUrl} />
                <span className="min-w-0 flex-1 truncate">{o.name}</span>
                {o.requiresTwoFactor && !o.isCurrent && <span className="text-xs text-muted-foreground">needs two-factor</span>}
              </DropdownMenuRadioItem>
            ))}
          </DropdownMenuRadioGroup>
          <DropdownMenuSeparator />
          <DropdownMenuItem asChild>
            <Link to="/organisation">
              <Building2Icon aria-hidden="true" />
              Organisation
            </Link>
          </DropdownMenuItem>
          <DropdownMenuItem asChild>
            <Link to="/organisation/new">
              <PlusIcon aria-hidden="true" />
              New organisation
            </Link>
          </DropdownMenuItem>
        </DropdownMenuContent>
      </DropdownMenu>
      {switchTo.error && (
        <Notice tone="warning" className="fixed right-4 bottom-4 z-50 max-w-sm shadow-lg">
          <span role="alert">{switchTo.error.message}</span>{' '}
          <Button variant="link" size="sm" className="h-auto px-0" onClick={() => switchTo.reset()}>
            Dismiss
          </Button>
        </Notice>
      )}
      {lost && (
        <Notice tone="warning" className="fixed right-4 bottom-4 z-50 max-w-sm shadow-lg">
          <span role="alert">
            You no longer have access to the organisation you were working in, and your last change
            there wasn&apos;t saved. You&apos;re now in {current?.name ?? 'another organisation'}.
          </span>{' '}
          <Button variant="link" size="sm" className="h-auto px-0" onClick={() => setLost(false)}>
            Dismiss
          </Button>
        </Notice>
      )}
    </>
  )
}
