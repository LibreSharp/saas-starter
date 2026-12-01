import type { PageHandle } from '../components/PageMeta'
import { SettingsLayout } from '../features/account/SettingsLayout'

// Settings: its tabs are the routes inside it (routes.ts).
export const handle: PageHandle = { title: 'Settings' }

export default SettingsLayout
