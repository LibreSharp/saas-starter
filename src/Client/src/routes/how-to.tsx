import { ContentIndexPage } from '../features/content/ContentPages'
import { indexRoute } from '../features/content/contentRoute'

// Public: the section's pages (content/how-to/*.md), pre-rendered to HTML (pages.ts).
const route = indexRoute('how-to')
export const handle = route.handle
export const meta = route.meta

export default function HowToRoute() {
  return <ContentIndexPage section="how-to" />
}
