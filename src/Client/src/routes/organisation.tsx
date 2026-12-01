import type { PageHandle } from '../components/PageMeta'
import { OrganisationLayout } from '../features/organisations/OrganisationPage'

// The current organisation: its tabs are the routes inside it (routes.ts).
export const handle: PageHandle = { title: 'Organisation' }

export default OrganisationLayout
