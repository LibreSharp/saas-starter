import type { PageHandle } from '../components/PageMeta'
import { PreferenceSettings } from '../features/account/SettingsPage'
import { NewOrganisationSection } from '../features/organisations/NewOrganisationSection'

export const handle: PageHandle = { title: 'Preferences · Settings' }

// With organisations: also starting a new one.
export default function PreferenceSettingsWithOrganisations() {
  return (
    <>
      <NewOrganisationSection />
      <PreferenceSettings />
    </>
  )
}
