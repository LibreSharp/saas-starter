import { Link, Navigate, Outlet, useLocation } from 'react-router'
import { NotFound } from '../../components/NotFound'
import { useMe, useTwoFactor } from '../account/accountQueries'
import { useAuth } from './useAuth'
import { Page } from '../../components/Page'
import { useTranslation } from 'react-i18next'
import { needsTwoFactorSetup } from '../../lib/api/authTokens'

// What the login page remembers: where to go after logging in, and a message to show (for
// example after registering or resetting a password).
export interface AuthLocationState {
  from?: { pathname: string; search?: string }
  notice?: string
}

// Layout route for pages that need a login: sends signed-out users to /login, remembering
// where they were going. Also runs on logout, which therefore lands on /login. When the app
// requires two-factor authentication of everyone, an account without it only gets as far as the
// page that sets it up.
export function RequireAuth() {
  const { isAuthenticated, isRestoring } = useAuth()
  const location = useLocation()
  if (isRestoring) return null
  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: location } satisfies AuthLocationState} />
  }
  if (needsTwoFactorSetup() && location.pathname !== '/settings/security') {
    return <Navigate to="/settings/security" replace />
  }
  return <Outlet />
}

// Layout route for the signed-out pages (/login, /register, password reset): once signed in,
// continue to the page the user was going to, or the Todos.
export function GuestOnly() {
  const { isAuthenticated, isRestoring } = useAuth()
  const state = useLocation().state as AuthLocationState | null
  if (isRestoring) return null
  if (isAuthenticated) {
    return <Navigate to={state?.from ? `${state.from.pathname}${state.from.search ?? ''}` : '/todos'} replace />
  }
  return <Outlet />
}

// Layout route for admin pages (inside RequireAuth): anyone without the Admin role sees the
// not-found page. This only hides the page; the API checks the role on every admin request.
export function RequireAdmin() {
  const me = useMe()
  if (me.isPending) return null
  if (!me.data?.roles.includes('Admin')) return <NotFound />
  return <RequireAdminTwoFactor />
}

// With Accounts:RequireTwoFactorForAdmins on, the API leaves the Admin role out of the tokens of
// admins without two-factor authentication, so the back office asks them to set it up first.
function RequireAdminTwoFactor() {
  const { t } = useTranslation()
  const twoFactor = useTwoFactor()
  if (twoFactor.isPending) return null
  if (twoFactor.data?.neededForBackOffice) {
    return (
      <Page
        title={t('auth.adminTwoFactorTitle')}
        description={t('auth.adminTwoFactorText')}
      >
        <Link to="/settings/security" className="text-sm text-primary underline underline-offset-4">
          {t('auth.goToSettings')}
        </Link>
      </Page>
    )
  }
  return <Outlet />
}
