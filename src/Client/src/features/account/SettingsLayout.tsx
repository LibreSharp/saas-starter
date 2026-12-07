import { Outlet } from 'react-router'
import { Page } from '../../components/Page'
import { useTranslation } from 'react-i18next'

// Settings (/settings): the signed-in user's own account, in tabs. Each tab is a route inside this
// one (routes.ts), with its sections in SettingsPage.tsx.
export function SettingsLayout() {
  const { t } = useTranslation()
  const settingsTabs = [
    { to: '/settings', label: t('settings.profile'), end: true },
    { to: '/settings/security', label: t('settings.security') },
    { to: '/settings/preferences', label: t('preferences.title') },
  ]
  return (
    <Page
      title={t('nav.settings')}
      description={t('settings.description')}
      tabs={{ label: t('nav.settings'), items: settingsTabs }}
    >
      <Outlet />
    </Page>
  )
}
