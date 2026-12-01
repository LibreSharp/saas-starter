import { AppShell, Layout } from './components/Layout'
import { AccountActions, GuestActions, Navigation } from './features/account/AccountNavigation'
import { PreferencesSync } from './features/account/PreferencesSync'
import { TermsGate } from './features/account/TermsGate'
import { AuthProvider } from './features/auth/AuthContext'
import { useAuth } from './features/auth/useAuth'

// The frame around every page (root.tsx renders it): for someone signed in, the app with its
// sidebar (navigation and user menu); otherwise the public header with "Log in" and "Register".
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
  const { isAuthenticated, isRestoring } = useAuth()
  if (isAuthenticated) return <AppShell nav={<Navigation />} account={<AccountActions />} />
  // A browser that was signed in, signing back in after a reload: the app's frame, filled in once
  // it has (so it doesn't flash the public header first).
  if (isRestoring) return <AppShell nav={null} account={null} />
  return <Layout actions={<GuestActions />} />
}
