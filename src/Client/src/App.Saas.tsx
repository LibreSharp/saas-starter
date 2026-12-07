import { Building2Icon } from 'lucide-react'
import { AppShell, Layout, NavItem } from './components/Layout'
import { AccountActions, GuestActions, Navigation } from './features/account/AccountNavigation'
import { PreferencesSync } from './features/account/PreferencesSync'
import { TermsGate } from './features/account/TermsGate'
import { AuthProvider } from './features/auth/AuthContext'
import { useAuth } from './features/auth/useAuth'
import { OrganisationSwitcher } from './features/organisations/OrganisationSwitcher'
import { TrialNotice } from './features/billing/TrialNotice'
import { useTranslation } from 'react-i18next'

// The frame around every page (root.tsx renders it): for someone signed in, the app with its
// sidebar (the organisation switcher, navigation and user menu); otherwise the public header with
// Pricing, "Log in" and "Register".
export function App() {
  return (
    <AuthProvider>
      <PreferencesSync />
      <TermsGate />
      <Shell />
    </AuthProvider>
  )
}

function Shell() {
  const { t } = useTranslation()
  const { isAuthenticated, isRestoring } = useAuth()
  if (isAuthenticated)
    return (
      <AppShell
        top={<OrganisationSwitcher />}
        nav={
          <>
            <Navigation
              manage={
                <NavItem to="/organisation" icon={Building2Icon}>
                  {t('organisation.title')}
                </NavItem>
              }
            />
            <TrialNotice />
          </>
        }
        account={<AccountActions />}
      />
    )
  // A browser that was signed in, signing back in after a reload: the app's frame, filled in once
  // it has (so it doesn't flash the public header first).
  if (isRestoring) return <AppShell nav={null} account={null} />
  return <Layout nav={<NavItem to="/pricing">{t('pricing.title')}</NavItem>} actions={<GuestActions />} />
}
