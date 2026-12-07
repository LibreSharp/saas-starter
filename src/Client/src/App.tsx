import { Layout, NavItem } from './components/Layout'
import { useTranslation } from 'react-i18next'

// The frame around every page (root.tsx renders it): the header, the current page and the footer.
export function App() {
  const { t } = useTranslation()
  return <Layout nav={<NavItem to="/todos">{t('todos.title')}</NavItem>} />
}
