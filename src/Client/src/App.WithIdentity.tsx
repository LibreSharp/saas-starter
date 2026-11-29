import { Layout } from './components/Layout'
import { AccountActions, Navigation } from './features/account/AccountNavigation'
import { PreferencesSync } from './features/account/PreferencesSync'
import { TermsGate } from './features/account/TermsGate'
import { AuthProvider } from './features/auth/AuthContext'

// The frame around every page (root.tsx renders it): the header, with the navigation and user
// menu of whoever is signed in, the current page and the footer.
export function App() {
  return (
    <AuthProvider>
      <PreferencesSync />
      <TermsGate />
      <Layout nav={<Navigation />} actions={<AccountActions />} />
    </AuthProvider>
  )
}
