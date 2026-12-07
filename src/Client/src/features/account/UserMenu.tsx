import { Link } from 'react-router'
import { ChevronsUpDownIcon } from 'lucide-react'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { useAuth } from '../auth/useAuth'
import { useMe } from './accountQueries'
import { UserAvatar } from './UserAvatar'
import { useTranslation } from 'react-i18next'

// The signed-in user's picture and name (just the picture on narrow screens), opening a menu
// with Settings and Log out.
export function UserMenu() {
  const { t } = useTranslation()
  const { logout } = useAuth()
  const me = useMe()
  const name = me.data?.displayName || me.data?.email || t('account.title')

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button
          variant="ghost"
          data-menu="account"
          className="h-auto min-w-0 justify-start gap-2.5 px-1.5 py-1.5 md:flex-1"
        >
          {me.data && <UserAvatar size="sm" email={me.data.email} name={me.data.displayName} pictureUrl={me.data.pictureUrl} />}
          <span className="hidden min-w-0 flex-1 truncate text-left text-sm font-medium md:block">{name}</span>
          {/* Just the picture on narrow screens; the name is still read out. */}
          <span className="sr-only md:hidden">{name}</span>
          <ChevronsUpDownIcon aria-hidden="true" className="hidden text-muted-foreground md:block" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="start" className="w-56">
        {me.data && (
          <DropdownMenuLabel className="font-normal">
            <div className="truncate font-medium">{me.data.displayName || me.data.email}</div>
            {me.data.displayName && <div className="truncate text-xs text-muted-foreground">{me.data.email}</div>}
          </DropdownMenuLabel>
        )}
        <DropdownMenuSeparator />
        <DropdownMenuItem asChild>
          <Link to="/settings">{t('nav.settings')}</Link>
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        {/* Clears the tokens; RequireAuth then redirects to /login. */}
        <DropdownMenuItem onSelect={() => void logout()}>{t('account.logOut')}</DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
