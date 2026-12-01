import { Outlet } from 'react-router'
import { Page } from '../../components/Page'
import { adminSections } from './adminSections'

// The frame of the back office (/admin): its sections as tabs, and the current one's page. Only
// for the Admin role (RequireAdmin in routes.ts); the API checks the role on every request too.
export function AdminLayout() {
  return (
    <Page
      title="Admin"
      description="The back office: everyone's accounts and the app's health."
      width="wide"
      tabs={{ label: 'Admin', items: adminSections }}
    >
      <Outlet />
    </Page>
  )
}
