import { Outlet } from 'react-router'
import { Page } from '../../components/Page'

// Settings (/settings): the signed-in user's own account, in tabs. Each tab is a route inside this
// one (routes.ts), with its sections in SettingsPage.tsx.
const settingsTabs = [
  { to: '/settings', label: 'Profile', end: true },
  { to: '/settings/security', label: 'Security' },
  { to: '/settings/preferences', label: 'Preferences' },
]

export function SettingsLayout() {
  return (
    <Page
      title="Settings"
      description="Your account: how you sign in, keep it secure, and hear from us."
      tabs={{ label: 'Settings', items: settingsTabs }}
    >
      <Outlet />
    </Page>
  )
}
