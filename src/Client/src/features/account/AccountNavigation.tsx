import type { ReactNode } from 'react'
import { Link } from 'react-router'
import {
  ListChecksIcon,
  SettingsIcon,
  ShieldCheckIcon,
} from 'lucide-react'
import { Button } from '@/components/ui/button'
import { NavGroup, NavItem } from '../../components/Layout'
import { useAuthOptions } from '../auth/authQueries'
import { NotificationBell } from '../notifications/NotificationBell'
import { useMe } from './accountQueries'
import { UserMenu } from './UserMenu'
import { useTranslation } from 'react-i18next'

// The signed-in app's navigation (the sidebar, components/Layout.tsx): the app's own pages first,
// then managing it. `manage` adds links at the top of the second group (Organisation).
// Add your own pages to the first group as you build them.
export function Navigation({ manage }: { manage?: ReactNode }) {
  const { t } = useTranslation()
  const me = useMe()
  return (
    <>
      <NavGroup>
        <NavItem to="/todos" icon={ListChecksIcon}>
          {t('todos.title')}
        </NavItem>
      </NavGroup>
      <NavGroup label={t('nav.manage')}>
        {manage}
        <NavItem to="/settings" icon={SettingsIcon}>
          {t('nav.settings')}
        </NavItem>
        {me.data?.roles.includes('Admin') && (
          <NavItem to="/admin" icon={ShieldCheckIcon}>
            {t('nav.admin')}
          </NavItem>
        )}
      </NavGroup>
    </>
  )
}

// The bottom of the signed-in sidebar (the right of the top bar on narrow screens): the user
// menu and the notifications.
export function AccountActions() {
  return (
    <>
      <UserMenu />
      <NotificationBell />
    </>
  )
}

// For someone signed out: "Log in", and "Register" when the app takes registrations.
export function GuestActions() {
  const { t } = useTranslation()
  const options = useAuthOptions()
  return (
    <div className="flex items-center gap-2 text-sm">
      <Button asChild variant="ghost" size="sm">
        <Link to="/login">{t('auth.logIn')}</Link>
      </Button>
      {options.data?.allowRegistration !== false && (
        <Button asChild size="sm">
          <Link to="/register">{t('auth.register')}</Link>
        </Button>
      )}
    </div>
  )
}
