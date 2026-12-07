import type { PageHandle } from '../components/PageMeta'
import { TermsPage } from '../features/legal/TermsPage'

// Public: search engines may index it, and the build pre-renders it to HTML (pages.ts). It is
// only linked from the footer and sign-up once Legal:TermsUrl is set to /terms.
export const handle: PageHandle = { title: 'Terms of service', index: true }

export default TermsPage
