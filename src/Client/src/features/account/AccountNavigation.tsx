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

// The signed-in app's navigation (the sidebar, components/Layout.tsx): the app's own pages first,
// then managing it. `manage` adds links at the top of the second group (Organisation).
// Add your own pages to the first group as you build them.
export function Navigation({ manage }: { manage?: ReactNode }) {
  const me = useMe()
  return (
    <>
      <NavGroup>
        <NavItem to="/todos" icon={ListChecksIcon}>
          Todos
        </NavItem>
      </NavGroup>
      <NavGroup label="Manage">
        {manage}
        <NavItem to="/settings" icon={SettingsIcon}>
          Settings
        </NavItem>
        {me.data?.roles.includes('Admin') && (
          <NavItem to="/admin" icon={ShieldCheckIcon}>
            Admin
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
  const options = useAuthOptions()
  return (
    <div className="flex items-center gap-2 text-sm">
      <Button asChild variant="ghost" size="sm">
        <Link to="/login">Log in</Link>
      </Button>
      {options.data?.allowRegistration !== false && (
        <Button asChild size="sm">
          <Link to="/register">Register</Link>
        </Button>
      )}
    </div>
  )
}
