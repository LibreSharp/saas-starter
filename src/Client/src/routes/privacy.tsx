import type { PageHandle } from '../components/PageMeta'
import { PrivacyPage } from '../features/legal/PrivacyPage'

// Public: search engines may index it, and the build pre-renders it to HTML (pages.ts). It is
// only linked from the footer and sign-up once Legal:PrivacyUrl is set to /privacy.
export const handle: PageHandle = { title: 'Privacy policy', index: true }

export default PrivacyPage
