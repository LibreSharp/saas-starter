import type { PageHandle } from '../components/PageMeta'
import { SecuritySettings } from '../features/account/SettingsPage'
import { ConnectionsSection } from '../features/integrations/ConnectionsSection'

export const handle: PageHandle = { title: 'Security · Settings' }

// With organisations: also the AI assistants and apps the person has connected.
export default function SecuritySettingsWithConnections() {
  return (
    <>
      <SecuritySettings />
      <ConnectionsSection />
    </>
  )
}
